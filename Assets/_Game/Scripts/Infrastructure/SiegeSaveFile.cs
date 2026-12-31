using System;
using System.IO;

namespace PokerDungeon.Infrastructure
{
    internal static class SiegeSaveFile
    {
        // Windows ERROR_UNABLE_TO_REMOVE_REPLACED leaves the source and destination in place.
        private const int UnableToRemoveReplaced = unchecked((int)0x80070497);

        internal static void Commit(string temp, string path, string backup, Action<string, string, string> replace)
        {
            if (!File.Exists(path))
            {
                File.Move(temp, path);
                return;
            }

            try { replace(temp, path, backup); }
            catch (IOException ex) when (ex.HResult == UnableToRemoveReplaced &&
                                        File.Exists(temp) && File.Exists(path))
            {
                // One immediate retry of the same flushed file. A damaged primary still gets no backup path.
                replace(temp, path, backup);
            }
        }
    }
}
