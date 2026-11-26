using System;
using System.IO;
using UnityEngine;

public sealed class GameDataRepository
{
    public int SlotIndex { get; }
    public string SavePath { get; }
    public string InspectableSavePath { get; }
    private readonly bool useLegacySlotFallback;
    private bool recoveredFromBackup;

    public GameDataRepository(int slotIndex = 0, string savePath = null)
    {
        SlotIndex = NormalizeSlotIndex(slotIndex);
        useLegacySlotFallback = SlotIndex == 0 && string.IsNullOrWhiteSpace(savePath);
        SavePath = string.IsNullOrWhiteSpace(savePath) ? GetDefaultSavePath(SlotIndex) : savePath;
        InspectableSavePath = string.IsNullOrWhiteSpace(savePath) ? GetInspectableSavePath(SlotIndex) : null;
    }

    public static string GetDefaultSavePath(int slotIndex = 0)
    {
        int normalizedSlotIndex = NormalizeSlotIndex(slotIndex);
        return Path.Combine(Application.persistentDataPath, $"GameSave_Slot{normalizedSlotIndex + 1}.json");
    }

    public static string GetInspectableSavePath(int slotIndex = 0)
    {
#if UNITY_EDITOR
        string dataPath = Application.dataPath;
        if (string.IsNullOrWhiteSpace(dataPath))
            return null;

        string rootPath = Path.GetDirectoryName(dataPath);
        if (string.IsNullOrWhiteSpace(rootPath))
            return null;

        int normalizedSlotIndex = NormalizeSlotIndex(slotIndex);
        return Path.Combine(rootPath, $"GameData_Slot{normalizedSlotIndex + 1}.json");
#else
        return null;
#endif
    }

    public bool Exists()
    {
        return TryGetReadablePath(out _);
    }

    public bool TryLoad(out GameData data)
    {
        data = null;
        recoveredFromBackup = false;

        if (!TryGetReadablePath(out string readablePath))
            return false;

        if (TryRead(readablePath, out data))
            return true;

        recoveredFromBackup = TryRead(readablePath + ".bak", out data);
        return recoveredFromBackup;
    }

    private static bool TryRead(string path, out GameData data)
    {
        data = null;
        try
        {
            string json = File.ReadAllText(path);
            data = JsonUtility.FromJson<GameData>(json);
            if (data == null)
                throw new InvalidDataException("Save did not contain game data.");
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
        catch (Exception e)
        {
            Debug.LogError($"[GameDataRepository] Failed to load save at {path}. {e.Message}");
            return false;
        }
    }

    public GameData LoadOrCreate()
    {
        if (TryLoad(out GameData loadedData))
        {
            // Only migrate a legacy/backup-only slot; ordinary reads must not rewrite a save.
            if (!File.Exists(SavePath))
                Save(loadedData);
            return loadedData;
        }

        if (Exists())
            throw new InvalidDataException($"Existing save for slot {SlotIndex + 1} could not be loaded. Files were preserved.");

        GameData freshData = new GameData();
        Save(freshData);
        CapstoneDiagnostics.EditorOnlyLog.Log($"[GameDataRepository] Save was missing. Recreated fresh data for slot {SlotIndex + 1} at: {InspectableSavePath}");
        return freshData;
    }

    public void Save(GameData data)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));

        string json = JsonUtility.ToJson(data, true);
        string directory = Path.GetDirectoryName(SavePath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        WriteAllTextAtomic(SavePath, json, preserveBackup: recoveredFromBackup);
        recoveredFromBackup = false;
        TryWriteInspectableCopy(json);
    }

    public void Delete()
    {
        if (File.Exists(SavePath))
            File.Delete(SavePath);
        if (File.Exists(SavePath + ".bak"))
            File.Delete(SavePath + ".bak");

        TryDeleteInspectableCopy();

        if (useLegacySlotFallback)
        {
            TryDeleteFile(GetLegacyDefaultSavePath());
            TryDeleteFile(GetLegacyDefaultSavePath() + ".bak");
            TryDeleteFile(GetLegacyInspectableSavePath());
            string legacyInspectablePath = GetLegacyInspectableSavePath();
            if (!string.IsNullOrWhiteSpace(legacyInspectablePath))
                TryDeleteFile(legacyInspectablePath + ".bak");
        }
    }

    private bool TryGetReadablePath(out string readablePath)
    {
        if (File.Exists(SavePath) || File.Exists(SavePath + ".bak"))
        {
            readablePath = SavePath;
            return true;
        }

        if (useLegacySlotFallback)
        {
            string legacySavePath = GetLegacyDefaultSavePath();
            if (!string.IsNullOrWhiteSpace(legacySavePath) &&
                (File.Exists(legacySavePath) || File.Exists(legacySavePath + ".bak")))
            {
                readablePath = legacySavePath;
                return true;
            }
        }

        readablePath = null;
        return false;
    }

    private void TryWriteInspectableCopy(string json)
    {
        if (string.IsNullOrWhiteSpace(InspectableSavePath))
            return;

        if (string.Equals(SavePath, InspectableSavePath, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            string directory = Path.GetDirectoryName(InspectableSavePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            WriteAllTextAtomic(InspectableSavePath, json);
        }
        catch (Exception e)
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning($"[GameDataRepository] Failed to write inspectable GameData copy: {e.Message}");
        }
    }

    private void TryDeleteInspectableCopy()
    {
        if (string.IsNullOrWhiteSpace(InspectableSavePath))
            return;

        if (string.Equals(SavePath, InspectableSavePath, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            if (File.Exists(InspectableSavePath))
                File.Delete(InspectableSavePath);
            if (File.Exists(InspectableSavePath + ".bak"))
                File.Delete(InspectableSavePath + ".bak");
        }
        catch (Exception e)
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning($"[GameDataRepository] Failed to delete inspectable GameData copy: {e.Message}");
        }
    }

    private static int NormalizeSlotIndex(int slotIndex)
    {
        return Mathf.Max(0, slotIndex);
    }

    private static void WriteAllTextAtomic(string path, string contents, bool preserveBackup = false)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Save path is null or empty.", nameof(path));

        string directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        string tempDirectory = string.IsNullOrWhiteSpace(directory) ? "." : directory;
        string tempPath = Path.Combine(
            tempDirectory,
            $"{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        string backupPath = path + ".bak";

        try
        {
            File.WriteAllText(tempPath, contents);

            if (!File.Exists(path))
            {
                File.Move(tempPath, path);
                return;
            }

            // Fail closed when atomic replacement is unavailable; never delete the live save first.
            File.Replace(tempPath, path, preserveBackup ? null : backupPath);
        }
        finally
        {
            TryDeleteFile(tempPath);
        }
    }

    private static string GetLegacyDefaultSavePath()
    {
        return Path.Combine(Application.persistentDataPath, "GameSave.json");
    }

    private static string GetLegacyInspectableSavePath()
    {
#if UNITY_EDITOR
        string dataPath = Application.dataPath;
        if (string.IsNullOrWhiteSpace(dataPath))
            return null;

        string rootPath = Path.GetDirectoryName(dataPath);
        if (string.IsNullOrWhiteSpace(rootPath))
            return null;

        return Path.Combine(rootPath, "GameData.json");
#else
        return null;
#endif
    }

    private static void TryDeleteFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception e)
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning($"[GameDataRepository] Failed to delete save file {path}: {e.Message}");
        }
    }
}
