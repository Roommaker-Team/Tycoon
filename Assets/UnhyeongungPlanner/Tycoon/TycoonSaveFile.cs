using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Unhyeongung.Tycoon
{
    [Serializable]
    internal sealed class TycoonGameSave
    {
        public int Version, Day;
        public TycoonDayController.DayPhase Phase;
        public float Remaining, Yaw, Pitch, VerticalSpeed, PlayerHeight, EyeHeight;
        public Vector3 Player;
        public string[] OpenDoors;
        public bool DoorClosePending;
        public UnityEngine.Random.State RandomState;
        public TycoonOperations.SavedState Economy;
        public TycoonStaff.SavedState Staff;
        public TycoonDelivery.SavedState Delivery;
        public TycoonCleaning.SavedState Cleaning;
        public TycoonVisitors.SavedState Visitors;
        public TycoonWinterLandscape.SavedState Landscape;

        internal bool IsValid(TycoonOperationConfig config = null)
        {
            return Version == TycoonSaveFile.Version && Day >= 1 && Enum.IsDefined(typeof(TycoonDayController.DayPhase), Phase) &&
                TycoonSaveFile.Finite(Player) && TycoonSaveFile.Finite(Yaw) && TycoonSaveFile.Finite(Pitch) &&
                TycoonSaveFile.Finite(VerticalSpeed) && TycoonSaveFile.Finite(PlayerHeight) && PlayerHeight > 0f &&
                TycoonSaveFile.Finite(EyeHeight) && EyeHeight > 0f && TycoonSaveFile.Finite(Remaining) && Remaining >= 0f &&
                OpenDoors != null && TycoonOperations.IsValidSave(Economy, config) &&
                Economy.Settled == (Phase == TycoonDayController.DayPhase.AfterClosing) &&
                (!Economy.Settled || Economy.Report.Day == Day) &&
                TycoonStaff.IsValidSave(Staff, Delivery, Phase == TycoonDayController.DayPhase.Open) &&
                TycoonDelivery.IsValidSave(Delivery) && (config == null || TycoonDelivery.IsValidSave(Delivery, config)) &&
                TycoonVisitors.IsValidSave(Visitors) && (config == null || Visitors.roster.ToHashSet().SetEquals(
                    config.VisitorPrefabs.Where(model => model != null).Select(model => model.name))) && TycoonCleaning.IsValidSave(Cleaning) &&
                TycoonWinterLandscape.IsValidSave(Landscape);
        }
    }

    internal static class TycoonSaveFile
    {
        [Serializable] private sealed class Envelope { public string Payload, Sha256; }
        internal const int Version = 1;
        internal static string Location => Path.Combine(Application.persistentDataPath, "Saves", "tycoon.json");
        internal static bool Exists => File.Exists(Location) || File.Exists(Location + ".bak");
        internal static TycoonGameSave Pending;
        internal static TycoonGameSave ReturnPoint;
        internal static string Notice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { Pending = ReturnPoint = null; Notice = null; }
        internal static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        internal static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        internal static bool Finite(Quaternion q) => Finite(q.x) && Finite(q.y) && Finite(q.z) && Finite(q.w);

        private static string Checksum(string json)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json)));
        }

        internal static void Write(TycoonGameSave save)
        {
            if (!save.IsValid()) throw new InvalidDataException("현재 게임 상태를 저장할 수 없습니다.");
            string json = JsonUtility.ToJson(save);
            string path = Location;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Envelope { Payload = json, Sha256 = Checksum(json) }));
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                // Read back the actual bytes, including validation after the Unity serialization round trip.
                ReadOne(temporary);
                if (File.Exists(path))
                {
                    // Preserve the last good backup if the primary was damaged outside the game.
                    bool keepOldPrimary = TryReadOne(path, out _);
                    File.Replace(temporary, path, keepOldPrimary ? path + ".bak" : null);
                }
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private static TycoonGameSave ReadOne(string path)
        {
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path, Encoding.UTF8));
            if (envelope == null || string.IsNullOrEmpty(envelope.Payload) || envelope.Sha256 != Checksum(envelope.Payload))
                throw new InvalidDataException("저장 파일의 내용이 손상되었습니다.");
            var game = JsonUtility.FromJson<TycoonGameSave>(envelope.Payload);
            if (game == null || !game.IsValid()) throw new InvalidDataException("읽을 수 없는 저장 형식입니다.");
            return game;
        }

        private static bool TryReadOne(string path, out TycoonGameSave game)
        {
            game = null;
            if (!File.Exists(path)) return false;
            try { game = ReadOne(path); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is InvalidDataException)
            { return false; }
        }

        internal static bool TryRead(out TycoonGameSave game, out string message)
        {
            if (TryReadOne(Location, out game)) { message = ""; return true; }
            if (TryReadOne(Location + ".bak", out game)) { message = "이전 백업을 불러왔습니다."; return true; }
            message = Exists ? "저장 파일을 읽을 수 없습니다." : "저장된 게임이 없습니다.";
            return false;
        }
    }
}
