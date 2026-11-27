using System;
using PokerDungeon.Application.Growth;
using UnityEngine;

namespace PokerDungeon.Infrastructure.Data
{
    public static class PrestigeStore
    {
        private const string Key = "PokerDungeon.Prestige.v1";

        public static PrestigeProgress Load()
        {
            if (UnityEngine.Application.isBatchMode || !PlayerPrefs.HasKey(Key)) return new PrestigeProgress();
            try
            {
                var save = JsonUtility.FromJson<Save>(PlayerPrefs.GetString(Key));
                if (save?.Levels != null)
                    return new PrestigeProgress(save.Stones, save.BestRound, save.Levels, save.CompletedRuns);
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("초월 기록을 읽을 수 없어 초기 상태로 시작합니다.");
            }
            return new PrestigeProgress();
        }

        [Serializable]
        private sealed class Save
        {
            public long Stones;
            public int BestRound;
            public int CompletedRuns;
            public int[] Levels;
        }
    }
}
