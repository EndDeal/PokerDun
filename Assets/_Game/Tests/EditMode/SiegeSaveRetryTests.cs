using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Infrastructure;

namespace PokerDungeon.Tests.EditMode
{
    public sealed class SiegeSaveRetryTests
    {
        [TestCase(false, 1)]
        [TestCase(true, 1)]
        [TestCase(false, 2)]
        [TestCase(true, 2)]
        [TestCase(false, 0)]
        [TestCase(true, 0)]
        public void RecoveringBrokenPrimaryRetriesOnlyRemoveFailureAndPreservesBackup(bool codex, int failures)
        {
            string folder = Path.Combine(Path.GetTempPath(), "SiegeRetry-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "save.json");
            Directory.CreateDirectory(folder);
            try
            {
                var book = new SiegeCodex();
                book.DiscoverRelic(1);
                var history = new SiegeHistory();
                Assert.That(codex ? new SiegeCodexStore(path).Save(book) :
                    new SiegeHistoryStore(path).Save(history), Is.True);
                byte[] backup = File.ReadAllBytes(path + ".bak");
                File.WriteAllText(path, "{");
                book.DiscoverRelic(2);
                int attempts = 0;
                string source = null;
                byte[] bytes = null;
                void Replace(string temp, string primary, string rotate)
                {
                    attempts++;
                    Assert.That(rotate, Is.Null);
                    if (attempts == 1)
                    {
                        source = temp;
                        bytes = File.ReadAllBytes(temp);
                    }
                    Assert.That(temp, Is.EqualTo(source));
                    Assert.That(File.ReadAllBytes(temp), Is.EqualTo(bytes));
                    if (failures == 0) throw new IOException("unrelated", unchecked((int)0x80070020));
                    if (attempts <= failures) throw new IOException("remove", unchecked((int)0x80070497));
                    File.Replace(temp, primary, rotate);
                }
                var type = codex ? typeof(SiegeCodexStore) : typeof(SiegeHistoryStore);
                var store = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new object[] { path, (Action<string, string, string>)Replace }, null);
                bool saved = codex ? ((SiegeCodexStore)store).Save(book) : ((SiegeHistoryStore)store).Save(history);
                Assert.That(saved, Is.EqualTo(failures == 1));
                Assert.That(attempts, Is.EqualTo(failures == 0 ? 1 : 2));
                Assert.That(File.ReadAllBytes(path + ".bak"), Is.EqualTo(backup));
                Assert.That(File.Exists(source), Is.False);
                if (saved) Assert.That(File.ReadAllBytes(path), Is.EqualTo(bytes));
                else Assert.That(File.ReadAllText(path), Is.EqualTo("{"));
            }
            finally
            {
                foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }
    }
}
