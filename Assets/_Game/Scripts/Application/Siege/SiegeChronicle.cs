using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Text;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    [DataContract]
    public sealed class SiegeVisit
    {
        [DataMember] public int Id { get; private set; }
        [DataMember] public int Wave { get; private set; }
        [DataMember] public int Choice { get; private set; }
        [DataMember] public bool Passed { get; private set; }
        [DataMember] public bool Positive { get; private set; }
        [DataMember] public string Title { get; private set; }
        [DataMember] public string Option { get; private set; }
        [DataMember] public string Result { get; private set; }

        internal SiegeVisit(int id, int wave, int choice, bool passed, bool positive,
            string title, string option, string result)
        {
            Id = id;
            Wave = wave;
            Choice = choice;
            Passed = passed;
            Positive = positive;
            Title = title;
            Option = option;
            Result = result;
        }
    }

    public sealed partial class SiegeRun
    {
        public bool Veterans { get; private set; }
        public int BestHandRank { get; private set; } = -1;
        public bool SpecialRoyal { get; private set; }
        public int[] MagicUses { get; } = new int[8];
        private readonly List<SiegeVisit> _visits = new List<SiegeVisit>(5);
        public IReadOnlyList<SiegeVisit> EncounterLog => _visits;

        // Campaign rules are fixed at the first offer. Loading a PDR4 run never upgrades it.
        public SiegeRun EnableVeterans()
        {
            if (Adventures && !IsPractice && Wave == 1 && Phase == "offer") Veterans = true;
            return this;
        }

        private void ConfirmHandRecord()
        {
            if (!Veterans) return;
            BestHandRank = Math.Max(BestHandRank, Rank);
            if (_specialUsed == SiegePotion.None) return;
            MagicUses[(int)_specialUsed - (int)SiegePotion.Glove]++;
            if (Rank == 9 && SiegeHand.Evaluate(_hand) != 9) SpecialRoyal = true;
        }

        // Count the final living army only after the player has won. A later tomb revival
        // keeps the individual's previous best and starts a fresh streak at the next win.
        private void CountSurvivors()
        {
            if (!Veterans) return;
            foreach (var ally in _participants)
            {
                ally.Survived = ally.Hp > 0 ? ally.Survived + 1 : 0;
                ally.BestSurvival = Math.Max(ally.BestSurvival, ally.Survived);
            }
        }

        private void WriteChronicle(BinaryWriter writer)
        {
            writer.Write((byte)(BestHandRank + 1));
            writer.Write(SpecialRoyal);
            foreach (int count in MagicUses) writer.Write((byte)count);
            // The main payload already stores the visit IDs via the seed, the decisions
            // and the roster in stable ID order. Never replay a reward on restore.
            foreach (var visit in _visits)
            {
                writer.Write((byte)visit.Choice);
                writer.Write(visit.Positive);
                WriteVisitText(writer, visit.Option);
                WriteVisitText(writer, visit.Result);
            }
            foreach (var ally in _participants)
            {
                writer.Write((byte)ally.Survived);
                writer.Write((byte)ally.BestSurvival);
            }
        }

        private static readonly UTF8Encoding VisitEncoding = new UTF8Encoding(false, true);

        private static void WriteVisitText(BinaryWriter writer, string value)
        {
            byte[] bytes = VisitEncoding.GetBytes(value);
            Require(bytes.Length is > 0 and <= 512);
            writer.Write((ushort)bytes.Length);
            writer.Write(bytes);
        }

        private static string ReadVisitText(BinaryReader reader)
        {
            int n = reader.ReadUInt16();
            Require(n is > 0 and <= 512);
            var bytes = reader.ReadBytes(n);
            Require(bytes.Length == n);
            string value = VisitEncoding.GetString(bytes);
            foreach (char c in value) Require(c != '<' && c != '>' && (!char.IsControl(c) || c == '\n'));
            return value;
        }

        private void ReadChronicle(BinaryReader reader)
        {
            int wins = EliteReward ? Wave : Wave - 1;
            int hands = Phase == "prepare" ? Wave : wins;
            BestHandRank = reader.ReadByte() - 1;
            Require(hands == 0 ? BestHandRank == -1 : BestHandRank is >= 0 and <= 9);
            SpecialRoyal = Flag(reader);
            int used = 0;
            for (int i = 0; i < MagicUses.Length; ++i)
                used += MagicUses[i] = reader.ReadByte();
            Require(used <= hands && (!SpecialRoyal || used > 0 && BestHandRank == 9));
            for (int i = 0; i < _resolvedEvents; ++i)
            {
                int id = _eventIds[i], choice = reader.ReadByte();
                bool pass = _eventDecisions[i] == byte.MaxValue, positive = Flag(reader);
                Require(pass ? !positive && (choice == OfferCount(id) - 1 || id == 2 && choice == 1)
                    : choice == _eventDecisions[i]);
                string option = ReadVisitText(reader), result = ReadVisitText(reader);
                _visits.Add(new SiegeVisit(id, _eventWaves[i], choice, pass, positive,
                    EncounterTitles[id], option, result));
            }
            foreach (var ally in _participants)
            {
                ally.Survived = reader.ReadByte();
                ally.BestSurvival = reader.ReadByte();
                Require(ally.Survived <= ally.BestSurvival && ally.BestSurvival <= wins - ally.SummonedAt + 1
                    && (ally.Hp > 0 || ally.Survived == 0));
            }
        }
    }
}
