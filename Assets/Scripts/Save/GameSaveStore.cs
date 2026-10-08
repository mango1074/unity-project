using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

// 임시 파일을 완성한 뒤 교체하므로 쓰는 도중 끊겨도 이전 저장을 보존합니다.
public static class GameSaveStore
{
    [Serializable]
    private sealed class Envelope { public int version = 1; public string payload; public string checksum; }
    private const long MaximumBytes = 8 * 1024 * 1024;

    private static string Hash(string text)
    {
        using (var sha = SHA256.Create())
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }

    private static GameSaveData Read(string path, Action<GameSaveData> validate)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new IOException("저장 파일이 없습니다.");
        if (info.Length <= 0 || info.Length > MaximumBytes) throw new IOException("저장 파일의 크기가 올바르지 않습니다.");
        var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path, Encoding.UTF8));
        if (envelope == null || envelope.version != 1 || string.IsNullOrEmpty(envelope.payload) ||
            envelope.checksum != Hash(envelope.payload)) throw new IOException("저장 파일이 손상되었거나 지원하지 않는 형식입니다.");
        var data = JsonUtility.FromJson<GameSaveData>(envelope.payload);
        if (data == null || data.version != 1) throw new IOException("지원하지 않는 저장 버전입니다.");
        validate?.Invoke(data);
        return data;
    }

    public static bool TryRead(string path, Action<GameSaveData> validate, out GameSaveData data, out string message)
    {
        data = null;
        try { data = Read(path, validate); message = "저장 파일을 확인했습니다."; return true; }
        catch (Exception exception)
        {
            message = exception.Message;
            if (!File.Exists(path + ".bak")) return false;
            try
            {
                data = Read(path + ".bak", validate);
                message = "현재 파일을 읽을 수 없어 이전 백업을 불러옵니다.";
                return true;
            }
            catch (Exception backupException) { message += " 백업: " + backupException.Message; return false; }
        }
    }

    public static void Write(string path, GameSaveData data, Action<GameSaveData> validate)
    {
        validate(data);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string payload = JsonUtility.ToJson(data);
        string json = JsonUtility.ToJson(new Envelope { payload = payload, checksum = Hash(payload) }, true);
        string temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
        Read(temporary, validate);
        if (!File.Exists(path)) { File.Move(temporary, path); return; }
        bool healthy = true;
        try { Read(path, validate); }
        catch { healthy = false; }
        if (!healthy) File.Copy(path, path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"));
        File.Replace(temporary, path, healthy ? path + ".bak" : null);
    }
}
