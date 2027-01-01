using System;
using System.Collections.Generic;
using PokerDungeon.Domain.Siege;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        private SiegePotion _specialUsed;
        private int _specialSlot = -1, _specialTarget = -1, _specialChoice = -1;

        public SiegePotion SpecialUsed => _specialUsed;
        public bool AwaitingSummon => Adventures && Phase == "draw" && Array.IndexOf(_cards, null) < 0;

        public static bool IsSpecial(SiegePotion item) =>
            item >= SiegePotion.Glove && item <= SiegePotion.Joker;

        private bool HasSpecialInBag()
        {
            foreach (var item in _potions)
                if (IsSpecial(item)) return true;
            return false;
        }

        // Keep each stream independent of opening order, target, belt slot and preview count.
        private SiegeRandom SpecialRandom(int stream)
        {
            var random = new SiegeRandom(unchecked(_seed ^ (Wave * 130363) ^ stream));
            random.Next();
            random.Next();
            return random;
        }

        private SiegePotion ShopSpecial()
        {
            const int regular = (int)SiegePotion.Joker - (int)SiegePotion.Glove;
            int ticket = SpecialRandom(0x53484F50).Pick(regular * _balance.SpecialWeight + _balance.JokerWeight);
            if (ticket >= regular * _balance.SpecialWeight) return SiegePotion.Joker;
            return (SiegePotion)((int)SiegePotion.Glove + ticket / _balance.SpecialWeight);
        }

        public bool CanUseSpecial(int slot, int target, int choice) => SpecialPreview(slot, target, choice) != null;

        public string SpecialPreview(int slot, int target, int choice)
        {
            if (!AwaitingSummon || HasPendingEvent || SpecialsBlocked || _specialUsed != SiegePotion.None)
                return null;
            var item = PotionAt(slot);
            if (IsPractice && (Wave != 1 || item != SiegePotion.Stone || target != 0 || choice != 1))
                return null;
            return SpecialResult(item, target, choice);
        }

        // Forecast on a detached hand. Even the lists that receive relic summons must
        // belong to the caller, never to the pending hand or its checkpoint.
        public bool TryPreviewSummons(int slot, int target, int choice, out int rank, out IReadOnlyList<string> summons)
        {
            rank = -1;
            summons = Array.Empty<string>();
            string result = SpecialPreview(slot, target, choice);
            if (result == null) return false;
            var cards = (string[])_cards.Clone();
            ChangeSpecialCards(cards, PotionAt(slot), target, choice, result);
            rank = SiegeHand.Evaluate(cards);
            var plan = new List<string>(8);
            SiegeHand.Plan(cards, rank, SiegeHand.SummonCards(cards, rank), _retained, _relics, _balance, plan, null);
            summons = plan;
            return true;
        }

        public bool UseSpecial(int slot, int target, int choice)
        {
            string result = SpecialPreview(slot, target, choice);
            if (result == null) return false;
            _specialUsed = _potions[slot];
            _specialSlot = slot;
            _specialTarget = target;
            _specialChoice = choice;
            _potions[slot] = SiegePotion.None;
            ApplySpecialCards(_specialUsed, target, choice, result);
            RefreshHandPreview();
            return true;
        }

        // The layout used by the joker picker differs from the clan order used by summons.
        private const string SpecialSuits = "hdcs";
        private const string SpecialFaces = "23456789TJQKA";
        private static readonly string[] SpecialDeck = MakeSpecialDeck();

        private static string[] MakeSpecialDeck()
        {
            var deck = new string[52];
            for (int i = 0; i < deck.Length; i++)
                deck[i] = new string(new[] { SpecialFaces[i % 13], SpecialSuits[i / 13] });
            return deck;
        }

        // Draw from the other 47 cards. Oracle's second result skips the first without retries.
        private string ReplacementCard(bool oracle, int choice)
        {
            var random = SpecialRandom(oracle ? 0x455945 : 0x48414E44);
            int index = random.Pick(47);
            if (choice == 1)
            {
                int other = random.Pick(46);
                index = other < index ? other : other + 1;
            }
            foreach (string card in SpecialDeck)
                if (Array.IndexOf(_hand, card) < 0 && index-- == 0) return card;
            return null;
        }

        // Always evaluate against the original deal, including when validating a checkpoint.
        private string SpecialResult(SiegePotion item, int target, int choice)
        {
            if (_hand == null || (uint)target >= 5 || !IsSpecial(item)) return null;
            string original = _hand[target];
            int face = SpecialFaces.IndexOf(original[0]);
            int suit = SpecialSuits.IndexOf(original[1]);
            switch (item)
            {
                case SiegePotion.Glove:
                    return (uint)choice < 5 && choice != target ? _hand[choice] : null;
                case SiegePotion.Copy:
                    if ((uint)choice >= 5 || choice == target) return null;
                    face = SpecialFaces.IndexOf(_hand[choice][0]);
                    break;
                case SiegePotion.Redraw:
                    return choice == 0 ? ReplacementCard(false, 0) : null;
                case SiegePotion.RedInk:
                case SiegePotion.BlackInk:
                    if ((uint)choice > 1) return null;
                    suit = item == SiegePotion.RedInk ? choice : choice + 2;
                    break;
                case SiegePotion.Stone:
                    if (choice != -1 && choice != 1) return null;
                    face += choice;
                    if ((uint)face >= 13) return null;
                    break;
                case SiegePotion.Oracle:
                    return target == 4 && (uint)choice < 2 ? ReplacementCard(true, choice) : null;
                case SiegePotion.Joker:
                    if ((uint)choice >= 52) return null;
                    face = choice % 13;
                    suit = choice / 13;
                    break;
                default:
                    return null;
            }
            string result = SpecialDeck[suit * 13 + face];
            return Array.IndexOf(_hand, result) < 0 ? result : null;
        }

        private void ApplySpecialCards(SiegePotion item, int target, int choice, string result) =>
            ChangeSpecialCards(_cards, item, target, choice, result);

        private void ChangeSpecialCards(string[] cards, SiegePotion item, int target, int choice, string result)
        {
            if (item == SiegePotion.Glove) cards[choice] = _hand[target];
            cards[target] = result;
        }
    }
}
