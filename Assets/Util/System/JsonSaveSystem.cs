using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Application.persistentDataPath 기반의 안전한 로컬 JSON 세이브/로드 시스템.
/// - 임시 파일(.tmp)에 먼저 기록 후 원본을 교체해 강제 종료 시 세이브 파일 손상을 방지한다.
/// - 간단한 XOR + Base64 난독화 옵션을 지원한다.
/// 사용 예:
///   JsonSaveSystem.Save("slot1", myData);
///   MyData data = JsonSaveSystem.Load&lt;MyData&gt;("slot1");
/// </summary>
public static class JsonSaveSystem
{
    private const string DefaultKey = "UnityUtilScripts_SaveKey_2026";
    private const string FileExt = ".sav";

    /// <summary> 슬롯 이름에 해당하는 전체 저장 경로 반환 </summary>
    public static string GetPath(string slotName)
    {
        string safeName = string.IsNullOrWhiteSpace(slotName) ? "default" : slotName.Trim();
        return Path.Combine(Application.persistentDataPath, safeName + FileExt);
    }

    /// <summary> 해당 슬롯의 세이브 파일이 존재하는지 확인 </summary>
    public static bool Exists(string slotName)
    {
        return File.Exists(GetPath(slotName));
    }

    /// <summary>
    /// 데이터를 JSON으로 직렬화해 안전하게 저장한다.
    /// </summary>
    /// <param name="slotName">저장 슬롯 이름 (예: "save01")</param>
    /// <param name="data">[Serializable] 데이터 객체</param>
    /// <param name="obfuscate">true면 XOR + Base64로 간단 난독화 저장</param>
    /// <param name="prettyPrint">난독화 미사용 시 보기 좋은 들여쓰기 적용 여부</param>
    public static bool Save<T>(string slotName, T data, bool obfuscate = false, bool prettyPrint = true)
    {
        if (data == null)
        {
            Debug.LogWarning("[JsonSaveSystem] 저장할 data가 null입니다.");
            return false;
        }

        string path = GetPath(slotName);
        string tempPath = path + ".tmp";
        string backupPath = path + ".bak";

        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string json = JsonUtility.ToJson(data, !obfuscate && prettyPrint);
            string payload = obfuscate ? EncodeXorBase64(json, DefaultKey) : json;

            // 임시 파일에 먼저 쓴 뒤 원자적으로 교체 (저장 중 크래시 방어)
            File.WriteAllText(tempPath, payload, Encoding.UTF8);

            if (File.Exists(path))
                File.Copy(path, backupPath, true);

            File.Copy(tempPath, path, true);
            File.Delete(tempPath);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[JsonSaveSystem] 저장 실패 ({slotName}): {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 저장된 JSON을 불러온다. 파일이 없거나 손상되면 백업(.bak)을 시도하고, 실패 시 defaultValue(또는 new T())를 반환한다.
    /// </summary>
    public static T Load<T>(string slotName, bool obfuscate = false, T defaultValue = default)
    {
        string path = GetPath(slotName);
        if (TryReadFile(path, obfuscate, out T result))
            return result;

        // 원본 로드 실패 시 백업 파일 복구 시도
        string backupPath = path + ".bak";
        if (TryReadFile(backupPath, obfuscate, out result))
        {
            Debug.LogWarning($"[JsonSaveSystem] 원본 파일 손상으로 백업에서 복구했습니다: {slotName}");
            return result;
        }

        return defaultValue;
    }

    /// <summary>
    /// 저장된 JSON을 TryParse 패턴으로 불러온다.
    /// </summary>
    public static bool TryLoad<T>(string slotName, out T data, bool obfuscate = false)
    {
        string path = GetPath(slotName);
        if (TryReadFile(path, obfuscate, out data))
            return true;

        return TryReadFile(path + ".bak", obfuscate, out data);
    }

    /// <summary>
    /// 해당 슬롯의 세이브 및 백업 파일을 삭제한다.
    /// </summary>
    public static void Delete(string slotName)
    {
        string path = GetPath(slotName);
        TryDeleteFile(path);
        TryDeleteFile(path + ".bak");
        TryDeleteFile(path + ".tmp");
    }

    private static bool TryReadFile<T>(string path, bool obfuscate, out T result)
    {
        result = default;
        if (!File.Exists(path)) return false;

        try
        {
            string raw = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrEmpty(raw)) return false;

            string json = obfuscate ? DecodeXorBase64(raw, DefaultKey) : raw;
            result = JsonUtility.FromJson<T>(json);
            return result != null;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[JsonSaveSystem] 파일 읽기 실패 ({path}): {ex.Message}");
            return false;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }

    private static string EncodeXorBase64(string plainText, string key)
    {
        byte[] data = Encoding.UTF8.GetBytes(plainText);
        byte[] keyBytes = Encoding.UTF8.GetBytes(key);
        for (int i = 0; i < data.Length; i++)
            data[i] ^= keyBytes[i % keyBytes.Length];
        return Convert.ToBase64String(data);
    }

    private static string DecodeXorBase64(string encoded, string key)
    {
        byte[] data = Convert.FromBase64String(encoded);
        byte[] keyBytes = Encoding.UTF8.GetBytes(key);
        for (int i = 0; i < data.Length; i++)
            data[i] ^= keyBytes[i % keyBytes.Length];
        return Encoding.UTF8.GetString(data);
    }
}
