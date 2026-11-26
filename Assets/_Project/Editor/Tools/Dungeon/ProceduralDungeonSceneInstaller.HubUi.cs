using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public static partial class ProceduralDungeonSceneInstaller
{
    private static void SyncHubUiIntoScene(Scene targetScene)
    {
        if (!targetScene.IsValid() || !targetScene.isLoaded)
            throw new InvalidOperationException("Target scene must be loaded before synchronizing Hub UI.");

        GameObject existingTargetRoot = FindInScene(targetScene, GlobalUiRootName);
        if (existingTargetRoot == null)
            throw new InvalidOperationException($"Target scene is missing {GlobalUiRootName}.");

        int targetSiblingIndex = existingTargetRoot.transform.GetSiblingIndex();
        List<(UnityEngine.Object owner, string propertyPath, UnityEngine.Object sourceObject)>
            externalReferences = CaptureExternalPrefabReferences(targetScene, existingTargetRoot);
        Scene hubScene = EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Additive);
        try
        {
            GameObject sourceRoot = FindInScene(hubScene, GlobalUiRootName);
            if (sourceRoot == null)
                throw new InvalidOperationException($"Hub scene is missing {GlobalUiRootName}.");

            if (PrefabUtility.GetOutermostPrefabInstanceRoot(sourceRoot) != sourceRoot)
            {
                throw new InvalidOperationException(
                    $"Hub {GlobalUiRootName} must be an outermost prefab instance root.");
            }

            GameObject prefabAsset = PrefabUtility.GetCorrespondingObjectFromOriginalSource(sourceRoot);
            if (prefabAsset == null)
                throw new InvalidOperationException($"Hub {GlobalUiRootName} has no source prefab asset.");

            PropertyModification[] hubModifications =
                PrefabUtility.GetPropertyModifications(sourceRoot) ??
                Array.Empty<PropertyModification>();

            UnityEngine.Object.DestroyImmediate(existingTargetRoot);
            GameObject replacement = PrefabUtility.InstantiatePrefab(
                prefabAsset,
                targetScene) as GameObject;
            if (replacement == null)
                throw new InvalidOperationException($"Failed to instantiate Hub {GlobalUiRootName} prefab.");

            replacement.transform.SetSiblingIndex(targetSiblingIndex);
            PrefabUtility.SetPropertyModifications(replacement, hubModifications);
            EditorUtility.SetDirty(replacement);

            int reboundReferenceCount = RebindExternalPrefabReferences(
                replacement,
                externalReferences);
            int repairedDialogueReferenceCount = RepairDialogueUiReferences(
                targetScene,
                replacement);
            VerifySynchronizedHubUi(sourceRoot, replacement, hubModifications);
            VerifyDialogueUiReferences(targetScene, replacement);
            Debug.Log(
                $"Hub UI scene references verified. Rebound={reboundReferenceCount}, " +
                $"RepairedDialogue={repairedDialogueReferenceCount}");
        }
        finally
        {
            EditorSceneManager.CloseScene(hubScene, true);
            SceneManager.SetActiveScene(targetScene);
        }
    }

    private static List<(UnityEngine.Object owner, string propertyPath, UnityEngine.Object sourceObject)>
        CaptureExternalPrefabReferences(Scene scene, GameObject prefabRoot)
    {
        List<(UnityEngine.Object owner, string propertyPath, UnityEngine.Object sourceObject)>
            results = new();
        GameObject[] sceneRoots = scene.GetRootGameObjects();
        for (int rootIndex = 0; rootIndex < sceneRoots.Length; rootIndex++)
        {
            Component[] components = sceneRoots[rootIndex].GetComponentsInChildren<Component>(true);
            for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
            {
                Component owner = components[componentIndex];
                if (owner == null || IsOwnedByRoot(owner, prefabRoot))
                    continue;

                SerializedObject serializedOwner = new(owner);
                SerializedProperty property = serializedOwner.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference)
                        continue;

                    UnityEngine.Object referencedObject = property.objectReferenceValue;
                    if (!IsOwnedByRoot(referencedObject, prefabRoot))
                        continue;

                    UnityEngine.Object sourceObject =
                        PrefabUtility.GetCorrespondingObjectFromOriginalSource(referencedObject);
                    if (sourceObject == null)
                    {
                        throw new InvalidOperationException(
                            $"Cannot preserve scene reference '{owner.name}.{property.propertyPath}' " +
                            $"because its {GlobalUiRootName} target has no prefab source object.");
                    }

                    results.Add((owner, property.propertyPath, sourceObject));
                }
            }
        }

        return results;
    }

    private static int RebindExternalPrefabReferences(
        GameObject replacementRoot,
        List<(UnityEngine.Object owner, string propertyPath, UnityEngine.Object sourceObject)> bindings)
    {
        Dictionary<UnityEngine.Object, UnityEngine.Object> instanceBySource =
            BuildPrefabInstanceObjectMap(replacementRoot);
        for (int i = 0; i < bindings.Count; i++)
        {
            (UnityEngine.Object owner, string propertyPath, UnityEngine.Object sourceObject) binding =
                bindings[i];
            if (binding.owner == null ||
                !instanceBySource.TryGetValue(binding.sourceObject, out UnityEngine.Object instanceObject))
            {
                throw new InvalidOperationException(
                    $"Failed to remap external {GlobalUiRootName} reference '{binding.propertyPath}'.");
            }

            SerializedObject serializedOwner = new(binding.owner);
            SerializedProperty property = serializedOwner.FindProperty(binding.propertyPath);
            if (property == null || property.propertyType != SerializedPropertyType.ObjectReference)
            {
                throw new InvalidOperationException(
                    $"Failed to find serialized scene reference '{binding.propertyPath}'.");
            }

            property.objectReferenceValue = instanceObject;
            serializedOwner.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(binding.owner);
        }

        return bindings.Count;
    }

    private static Dictionary<UnityEngine.Object, UnityEngine.Object> BuildPrefabInstanceObjectMap(
        GameObject instanceRoot)
    {
        Dictionary<UnityEngine.Object, UnityEngine.Object> results = new();
        Transform[] transforms = instanceRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < transforms.Length; i++)
        {
            GameObject instanceObject = transforms[i].gameObject;
            AddPrefabInstanceObjectMapping(instanceObject, results);

            Component[] components = instanceObject.GetComponents<Component>();
            for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
            {
                if (components[componentIndex] != null)
                    AddPrefabInstanceObjectMapping(components[componentIndex], results);
            }
        }

        return results;
    }

    private static void AddPrefabInstanceObjectMapping(
        UnityEngine.Object instanceObject,
        Dictionary<UnityEngine.Object, UnityEngine.Object> results)
    {
        UnityEngine.Object sourceObject =
            PrefabUtility.GetCorrespondingObjectFromOriginalSource(instanceObject);
        if (sourceObject != null)
            results[sourceObject] = instanceObject;
    }

    private static bool IsOwnedByRoot(UnityEngine.Object value, GameObject root)
    {
        Transform valueTransform = value switch
        {
            GameObject gameObject => gameObject.transform,
            Component component => component.transform,
            _ => null
        };
        return valueTransform != null &&
            (valueTransform == root.transform || valueTransform.IsChildOf(root.transform));
    }

    private static int RepairDialogueUiReferences(Scene scene, GameObject uiRoot)
    {
        DialogueView dialogueView = uiRoot.GetComponentInChildren<DialogueView>(true);
        PortraitController portraitController =
            uiRoot.GetComponentInChildren<PortraitController>(true);
        if (dialogueView == null || portraitController == null)
        {
            throw new InvalidOperationException(
                $"Synchronized {GlobalUiRootName} requires DialogueView and PortraitController.");
        }

        int repairCount = 0;
        List<DialogueController> dialogueControllers =
            FindComponentsInScene<DialogueController>(scene);
        for (int i = 0; i < dialogueControllers.Count; i++)
        {
            SerializedObject serializedController = new(dialogueControllers[i]);
            repairCount += AssignObjectReferenceIfMissing(
                serializedController,
                "view",
                dialogueView);
            repairCount += AssignObjectReferenceIfMissing(
                serializedController,
                "portraitController",
                portraitController);
            serializedController.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dialogueControllers[i]);
        }

        List<CinematicDirector> cinematicDirectors =
            FindComponentsInScene<CinematicDirector>(scene);
        for (int i = 0; i < cinematicDirectors.Count; i++)
        {
            SerializedObject serializedDirector = new(cinematicDirectors[i]);
            repairCount += AssignObjectReferenceIfMissing(
                serializedDirector,
                "portraitController",
                portraitController);
            serializedDirector.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cinematicDirectors[i]);
        }

        return repairCount;
    }

    private static int AssignObjectReferenceIfMissing(
        SerializedObject owner,
        string propertyPath,
        UnityEngine.Object value)
    {
        SerializedProperty property = owner.FindProperty(propertyPath);
        if (property == null || property.propertyType != SerializedPropertyType.ObjectReference)
            throw new InvalidOperationException($"Missing serialized object property: {propertyPath}");

        if (property.objectReferenceValue != null)
            return 0;

        property.objectReferenceValue = value;
        return 1;
    }

    private static void VerifyDialogueUiReferences(Scene scene, GameObject uiRoot)
    {
        DialogueView expectedView = uiRoot.GetComponentInChildren<DialogueView>(true);
        PortraitController expectedPortrait =
            uiRoot.GetComponentInChildren<PortraitController>(true);

        List<DialogueController> dialogueControllers =
            FindComponentsInScene<DialogueController>(scene);
        for (int i = 0; i < dialogueControllers.Count; i++)
        {
            SerializedObject serializedController = new(dialogueControllers[i]);
            if (serializedController.FindProperty("view").objectReferenceValue != expectedView ||
                serializedController.FindProperty("portraitController").objectReferenceValue != expectedPortrait)
            {
                throw new InvalidOperationException(
                    "DialogueController references do not point to the synchronized Hub UI.");
            }
        }

        List<CinematicDirector> cinematicDirectors =
            FindComponentsInScene<CinematicDirector>(scene);
        for (int i = 0; i < cinematicDirectors.Count; i++)
        {
            SerializedObject serializedDirector = new(cinematicDirectors[i]);
            if (serializedDirector.FindProperty("portraitController").objectReferenceValue != expectedPortrait)
            {
                throw new InvalidOperationException(
                    "CinematicDirector does not reference the synchronized Hub portrait UI.");
            }
        }
    }

    private static List<T> FindComponentsInScene<T>(Scene scene) where T : Component
    {
        List<T> results = new();
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
            results.AddRange(roots[i].GetComponentsInChildren<T>(true));

        return results;
    }

    private static void VerifySynchronizedHubUi(
        GameObject sourceRoot,
        GameObject targetRoot,
        PropertyModification[] sourceModifications)
    {
        if (sourceRoot.activeSelf != targetRoot.activeSelf)
        {
            throw new InvalidOperationException(
                $"Synchronized {GlobalUiRootName} active state does not match Hub.");
        }

        List<string> sourceHierarchy = CollectHierarchySignature(sourceRoot);
        List<string> targetHierarchy = CollectHierarchySignature(targetRoot);
        if (sourceHierarchy.Count != targetHierarchy.Count)
        {
            throw new InvalidOperationException(
                $"Synchronized {GlobalUiRootName} hierarchy count does not match Hub. " +
                $"Hub={sourceHierarchy.Count}, Target={targetHierarchy.Count}");
        }

        for (int i = 0; i < sourceHierarchy.Count; i++)
        {
            if (sourceHierarchy[i] == targetHierarchy[i])
                continue;

            throw new InvalidOperationException(
                $"Synchronized {GlobalUiRootName} hierarchy differs at index {i}. " +
                $"Hub={sourceHierarchy[i]}, Target={targetHierarchy[i]}");
        }

        PropertyModification[] targetModifications =
            PrefabUtility.GetPropertyModifications(targetRoot) ??
            Array.Empty<PropertyModification>();
        List<string> sourceSignatures = CollectModificationSignatures(sourceModifications);
        List<string> targetSignatures = CollectModificationSignatures(targetModifications);
        if (sourceSignatures.Count != targetSignatures.Count)
        {
            throw new InvalidOperationException(
                $"Synchronized {GlobalUiRootName} override count does not match Hub. " +
                $"Hub={sourceSignatures.Count}, Target={targetSignatures.Count}");
        }

        for (int i = 0; i < sourceSignatures.Count; i++)
        {
            if (sourceSignatures[i] == targetSignatures[i])
                continue;

            throw new InvalidOperationException(
                $"Synchronized {GlobalUiRootName} prefab override differs at index {i}.");
        }

        Debug.Log(
            $"Hub UI verification passed. Active={targetRoot.activeSelf}, " +
            $"Overrides={targetSignatures.Count}, HierarchyEntries={targetHierarchy.Count}");
    }

    private static List<string> CollectHierarchySignature(GameObject root)
    {
        List<string> results = new();
        CollectHierarchySignature(root.transform, string.Empty, results);
        return results;
    }

    private static void CollectHierarchySignature(
        Transform current,
        string parentPath,
        List<string> results)
    {
        string path = string.IsNullOrEmpty(parentPath)
            ? current.name
            : $"{parentPath}/{current.GetSiblingIndex()}:{current.name}";
        Component[] components = current.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            string componentType = components[i] != null
                ? components[i].GetType().FullName
                : "MissingScript";
            results.Add($"{path}|{i}|{componentType}");
        }

        for (int i = 0; i < current.childCount; i++)
            CollectHierarchySignature(current.GetChild(i), path, results);
    }

    private static List<string> CollectModificationSignatures(
        PropertyModification[] modifications)
    {
        List<string> results = new(modifications.Length);
        for (int i = 0; i < modifications.Length; i++)
        {
            PropertyModification modification = modifications[i];
            results.Add(
                $"{GetPrefabObjectIdentity(modification.target)}|" +
                $"{modification.propertyPath}|{modification.value}|" +
                $"{GetPrefabObjectIdentity(modification.objectReference)}");
        }

        results.Sort(StringComparer.Ordinal);
        return results;
    }

    private static string GetPrefabObjectIdentity(UnityEngine.Object value)
    {
        if (value == null)
            return "null";

        UnityEngine.Object source =
            PrefabUtility.GetCorrespondingObjectFromOriginalSource(value);
        UnityEngine.Object identity = source != null ? source : value;
        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                identity,
                out string guid,
                out long localId))
        {
            return $"{guid}:{localId}";
        }

        return $"{identity.GetType().FullName}:{identity.name}";
    }
}
