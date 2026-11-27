using System;
using System.IO;
using PokerDungeon.Application.Growth;
using UnityEngine;

namespace PokerDungeon.Infrastructure.Data
{
    [Serializable]
    public sealed class GameSaveData
    {
        public int Version = GameSaveStore.CurrentVersion;
        public DungeonRunSnapshot Run;
        public long LastPrestigeReward;
        public long Stones;
        public int BestRound;
        public int CompletedRuns;
        public int[] UpgradeLevels;
        public SavedOptions Options;

        public PrestigeProgress ReadProfile() => new PrestigeProgress(Stones, BestRound, UpgradeLevels, CompletedRuns);
    }

    [Serializable]
    public sealed class SavedOptions
    {
        public bool StartNextRound;
        public int PromoteRoom;
        public int ReforgeRoom;
        public string TargetCard;
        public bool ChooseRelic;
        public RelicEffect RelicPriority;
        public int Speed = 1;
        public bool Sound = true;
    }

    public static class GameSaveStore
    {
        public const int CurrentVersion = 1;
        public static string DefaultPath => Path.Combine(UnityEngine.Application.persistentDataPath, "dungeon-save.json");

        public static GameSaveData Read(string path) => ReadOne(path) ?? ReadOne(path + ".bak");

        private static GameSaveData ReadOne(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var save = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
                if (save == null || save.Version != CurrentVersion || save.UpgradeLevels == null)
                    return null;
                save.ReadProfile();
                return save;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                              exception is ArgumentException)
            {
                return null;
            }
        }

        public static void Write(string path, GameSaveData save)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(directory);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(save));
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }
    }
}
