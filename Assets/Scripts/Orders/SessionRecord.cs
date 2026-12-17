using UnityEngine;

namespace ReDesign.Orders
{
    public static class SessionRecord
    {
        private const string Key = "ReDesign.BestSessionScore";

        public static int BestScore => ReadBest(Key);

        public static bool TrySetBest(int completedSessionScore) => TrySetBest(Key, completedSessionScore);

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }

        internal static int ReadBest(string key) => Mathf.Max(0, PlayerPrefs.GetInt(key, 0));

        internal static bool TrySetBest(string key, int completedSessionScore)
        {
            if (completedSessionScore <= ReadBest(key))
                return false;

            PlayerPrefs.SetInt(key, completedSessionScore);
            PlayerPrefs.Save();
            return true;
        }
    }
}
