Shader "Custom/BuffyTrainingRock"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("External Alpha Enabled", Float) = 0
        [PerRendererData] _FlashAmount ("Flash", Float) = 0
        [PerRendererData] _Reveal ("Hero center XY and fade", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            float4 _Reveal;
            float _FlashAmount;
            struct rockVaryings
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 delta : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            rockVaryings vert(appdata_t v)
            {
                rockVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 local = UnityFlipSprite(v.vertex, _Flip);
                o.vertex = UnityObjectToClipPos(local);
                o.color = v.color * _Color * _RendererColor;
                o.uv = v.texcoord;
                o.delta = (mul(unity_ObjectToWorld, local).xy - _Reveal.xy) * 16.0;
                return o;
            }

            fixed4 frag(rockVaryings i) : SV_Target
            {
                fixed4 c = SampleSpriteTexture(i.uv) * i.color;
                float radius = length(floor(i.delta + 0.5) / float2(19.0, 22.0));
                c.a *= 1.0 - _Reveal.z * (1.0 - smoothstep(0.48, 1.0, radius));
                c.rgb = lerp(c.rgb, fixed3(1,1,1), saturate(_FlashAmount)) * c.a;
                return c;
            }
            ENDCG
        }
    }
}
