using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace UnityGAS
{
    /*
[프로젝트 규칙: HP는 상태값(State)이다]
- HP는 Modifier/Regeneration/Percent 변경을 금지한다.
- HP 변경은 델타(Add) 방식(데미지/회복)만 허용한다.
- 버프/패시브는 MaxHP 또는 DamageTakenMultiplier/HealingMultiplier 같은 별도 Attribute로 표현한다.
*/
    /*
    [책임]
    - (AttributeDefinition 1개에 대응하는) 런타임 Attribute 상태를 보관/갱신한다.
    - BaseValue(기본/상태값)과 CurrentValue(최종 계산값)를 관리한다.
    - Modifier(지속/영구 효과) 만료, 재생(옵션), 동적 최대치(MaxValueGetter) 등 시간/규칙 기반 처리를 수행한다.
    - 값 변경 시 OnValueChanged 이벤트를 발행한다.

    [규칙/계약]
    - CurrentValue는 "계산 결과"이므로 직접 Set하지 않는다(재계산 시 덮어써질 수 있음).
    - 외부 시스템은 AttributeValue를 직접 조작하지 말고 AttributeSet의 공식 API(델타/모디파이어)를 통해 변경한다.

    [주의/경고]
    - Percent(%) 의미가 '지속(overlay)'인지 '커밋(base 변경)'인지 섞이면 혼란/버그가 발생한다.
    - 이 Attribute가 HP처럼 '상태값'이라면 Modifier 허용 여부를 명확히 규정한다.
    */
    // 책임: 단일 AttributeDefinition의 런타임 값, modifier, clamp/recalculate 상태를 보관한다.
    [Serializable]
    public class AttributeValue : IReadOnlyAttributeValue
    {
        public AttributeDefinition Definition { get; }
        public float BaseValue { get; private set; }
        public float CurrentValue { get; private set; }

        // ✅ 동적 Max (예: Health의 max를 MaxHealth.CurrentValue로)
        public Func<float> MaxValueGetter { get; private set; }

        private readonly List<AttributeModifier> modifiers = new List<AttributeModifier>();
        private float lastDamageTime;
        private bool keepBaseWithinClamp;

        public Action<float, float> OnValueChanged;
        internal AttributeSet Owner { get; set; }
        internal uint NotificationVersion { get; set; }
        private bool dirty;

        public AttributeValue(AttributeDefinition definition)
        {
            Definition = definition;
            BaseValue = definition.defaultBaseValue;
            dirty = true;
            RecalculateValue(); // 초기 CurrentValue 세팅
        }

        public void SetMaxValueGetter(Func<float> getter)
        {
            MaxValueGetter = getter;
            dirty = true;
        }

        // Detached, unticked copy for acquisition previews. No live callbacks or modifier timers are changed.
        internal AttributeValue CreatePreviewCopy()
        {
            var copy = new AttributeValue(Definition);
            copy.BaseValue = BaseValue;
            copy.CurrentValue = CurrentValue;
            copy.keepBaseWithinClamp = keepBaseWithinClamp;
            foreach (var modifier in modifiers)
            {
                if (modifier == null) continue;
                var cloned = new AttributeModifier(modifier.Type, modifier.Value, modifier.Source, modifier.Duration);
                cloned.Update(modifier.Duration - modifier.TimeRemaining);
                copy.modifiers.Add(cloned);
            }
            return copy;
        }

        /// <summary>
        /// 책임 : 이 AttributeValue가 재계산 시 base 값까지 clamp 영역 안으로 정규화할지 결정한다.
        /// Health처럼 상태형 값은 숨은 base 초과분이 남지 않도록 true로 바인딩한다.
        /// </summary>
        public void SetClampNormalizationPolicy(bool shouldKeepBaseWithinClamp)
        {
            keepBaseWithinClamp = shouldKeepBaseWithinClamp;
            dirty = true;
        }

        public void MarkDirty()
        {
            dirty = true;
        }

        // ✅ 즉시 clamp가 필요한 경우(예: MaxHealth가 내려간 순간)
        public void ForceRecalculate()
            => ForceRecalculate(AttributeChangeReason.Unspecified);

        internal void ForceRecalculate(AttributeChangeReason reason)
        {
            dirty = false;
            RecalculateValue(reason);
        }

        public void SetBaseValue(float value)
        {
            if (Math.Abs(BaseValue - value) < 0.0001f) return;
            BaseValue = value;
            dirty = true;
        }

        public void AddBaseValue(float delta)
        {
            if (Math.Abs(delta) < 0.0001f) return;
            BaseValue += delta;
            dirty = true;
        }

        public void AddModifier(AttributeModifier modifier)
        {
            modifiers.Add(modifier);
            dirty = true;
        }

        public void RemoveModifier(AttributeModifier modifier)
        {
            modifiers.Remove(modifier);
            dirty = true;
        }

        /// <summary>
        /// 책임 : 지정 source의 modifier를 제거하고 실제 변경 여부를 반환해 상위 AttributeSet이 필요한 값만 재계산하게 한다.
        /// </summary>
        public bool RemoveModifiersFromSource(UnityEngine.Object source)
        {
            int removedCount = modifiers.RemoveAll(mod => mod.Source == source);
            if (removedCount <= 0)
                return false;

            dirty = true;
            return true;
        }

        public void ClearAllModifiers()
        {
            if (modifiers.Count == 0) return;
            modifiers.Clear();
            dirty = true;
        }

        /// <summary>
        /// 책임 : 현재 적용 중인 Flat modifier 총합을 계산해 제공한다.
        /// current 복원 시 base 역산의 입력값으로 사용된다.
        /// </summary>
        public float GetFlatModifierSum()
        {
            GetModifierSums(out float flatSum, out _);
            return flatSum;
        }

        /// <summary>
        /// 책임 : 현재 적용 중인 Percent modifier 총합을 계산해 제공한다.
        /// current 복원 시 base 역산의 입력값으로 사용된다.
        /// </summary>
        public float GetPercentModifierSum()
        {
            GetModifierSums(out _, out float percentSum);
            return percentSum;
        }

        /// <summary>
        /// 책임 : 현재 modifier/clamp 규칙을 유지한 채 목표 current 값을 만들 수 있도록
        /// 필요한 base 값을 역산하여 설정한다.
        /// 복원 시점의 현재 HP/MP 같은 상태값을 되살릴 때 사용한다.
        /// </summary>
        public bool TrySetCurrentValue(float targetCurrentValue)
        {
            float clampedTarget = DeferMaxClamp ? targetCurrentValue :
                Mathf.Clamp(targetCurrentValue, Definition.minValue, GetMaxForClamp());

            float flatSum = GetFlatModifierSum();
            float percentSum = GetPercentModifierSum();
            float multiplier = 1f + percentSum;

            // multiplier가 0이면 역산 불가
            if (Mathf.Abs(multiplier) < 0.0001f)
                return false;

            float requiredBase = (clampedTarget / multiplier) - flatSum;

            BaseValue = requiredBase;
            dirty = false;
            RecalculateValue();
            return true;
        }

        /// <summary>
        /// 책임 : 현재 AttributeValue에 특정 source 제거와 임시 modifier 추가를 가정했을 때의 CurrentValue를 계산한다.
        /// 유물 교체/해제처럼 실제 적용 전에 결과 체력을 검증해야 하는 경로에서 사용한다.
        /// </summary>
        public float CalculateProjectedCurrentValue(
            UnityEngine.Object removedSource,
            IReadOnlyList<AttributeModifier> addedModifiers)
        {
            float flatModifiers = 0f;
            float percentModifiers = 0f;

            for (int i = 0; i < modifiers.Count; i++)
            {
                AttributeModifier modifier = modifiers[i];
                if (modifier == null)
                    continue;

                if (removedSource != null && modifier.Source == removedSource)
                    continue;

                AccumulateModifier(modifier, ref flatModifiers, ref percentModifiers);
            }

            if (addedModifiers != null)
            {
                for (int i = 0; i < addedModifiers.Count; i++)
                {
                    AttributeModifier modifier = addedModifiers[i];
                    if (modifier == null)
                        continue;

                    AccumulateModifier(modifier, ref flatModifiers, ref percentModifiers);
                }
            }

            float max = GetMaxForClamp();
            float projected = BaseValue + flatModifiers;
            projected *= 1f + percentModifiers;
            return Mathf.Clamp(projected, Definition.minValue, max);
        }

        private static void AccumulateModifier(
            AttributeModifier modifier,
            ref float flatModifiers,
            ref float percentModifiers)
        {
            if (modifier.Type == ModifierType.Flat)
                flatModifiers += modifier.Value;
            else if (modifier.Type == ModifierType.Percent)
                percentModifiers += modifier.Value;
        }

        public void Update(float deltaTime)
        {
            for (int i = modifiers.Count - 1; i >= 0; i--)
            {
                modifiers[i].Update(deltaTime);
                if (!modifiers[i].IsPermanent && modifiers[i].TimeRemaining <= 0)
                {
                    modifiers.RemoveAt(i);
                    dirty = true;
                }
            }

            float max = GetMaxForClamp();

            // ✅ regen도 동적 max 기준
            if (Definition.hasRegeneration && CurrentValue < max)
            {
                if (Time.time - lastDamageTime >= Definition.regenerationDelay)
                {
                    AddBaseValue(Definition.regenerationRate * deltaTime); // dirty=true
                }
            }

            if (dirty)
            {
                dirty = false;
                RecalculateValue();
            }
        }

        private float GetMaxForClamp()
        {
            float max = Definition.maxValue;
            if (MaxValueGetter != null)
            {
                try { max = MaxValueGetter(); }
                catch { max = Definition.maxValue; }
            }

            if (max < Definition.minValue) max = Definition.minValue;
            return max;
        }

        private bool DeferMaxClamp => keepBaseWithinClamp && Owner is not null && Owner.IsBatching;

        internal void RecalculateSilently() => RecalculateValue(silent: true);

        internal static bool HasChanged(float before, float after) =>
            (before > 0f && after <= 0f) || Math.Abs(before - after) > 0.001f;

        internal void NotifyChanged(float before, float after)
        {
            OnValueChanged?.Invoke(before, after);
            if (after < before)
                lastDamageTime = Time.time;
        }

        private void RecalculateValue(AttributeChangeReason reason = AttributeChangeReason.Unspecified, bool silent = false)
        {
            float oldValue = CurrentValue;
            float max = GetMaxForClamp();
            float normalizedBase = BaseValue;

            if (keepBaseWithinClamp && !DeferMaxClamp)
            {
                normalizedBase = Mathf.Clamp(BaseValue, Definition.minValue, max);
                BaseValue = normalizedBase;
            }

            float finalValue = normalizedBase;

            GetModifierSums(out float flatModifiers, out float percentModifiers);

            finalValue += flatModifiers;
            finalValue *= (1f + percentModifiers);

            CurrentValue = Mathf.Clamp(finalValue, Definition.minValue, max);

            // 사망처럼 0 도달에 의존하는 처리는 작은 잔여 값도 반드시 통지한다.
            if (silent) return;
            if (Owner is not null && Owner.IsBatching)
                Owner.RecordChange(this, oldValue, reason);
            else if (HasChanged(oldValue, CurrentValue))
            {
                if (Owner is not null) Owner.RecordChange(this, oldValue, reason);
                else NotifyChanged(oldValue, CurrentValue);
            }
        }

        /// <summary>
        /// 책임 : 현재 modifier 합계를 할당 없이 한 번의 순회로 계산해 장비 변경과 매 프레임 재계산 비용을 줄인다.
        /// </summary>
        private void GetModifierSums(out float flatSum, out float percentSum)
        {
            flatSum = 0f;
            percentSum = 0f;

            for (int i = 0; i < modifiers.Count; i++)
            {
                AttributeModifier modifier = modifiers[i];
                if (modifier == null)
                    continue;

                if (modifier.Type == ModifierType.Flat)
                    flatSum += modifier.Value;
                else if (modifier.Type == ModifierType.Percent)
                    percentSum += modifier.Value;
            }
        }
    }
}
