using System;
using System.IO;

namespace PokerDungeon.Application.Siege
{
    public sealed partial class SiegeRun
    {
        // Store decisions, not a second inventory. The seed always regenerates the same five visits.
        private void WriteAdventure(BinaryWriter writer)
        {
            writer.Write((byte)_resolvedEvents);
            for (int i = 0; i < _resolvedEvents; i++) writer.Write((byte)_eventDecisions[i]);
            writer.Write((byte)_specialUsed);
            if (_specialUsed == SiegePotion.None) return;
            writer.Write((byte)_specialSlot);
            writer.Write((byte)_specialTarget);
            writer.Write((sbyte)_specialChoice);
        }

        private void ReadAdventure(BinaryReader reader)
        {
            _resolvedEvents = reader.ReadByte();
            Require(_resolvedEvents <= _eventIds.Length);
            for (int i = 0; i < _eventIds.Length; i++)
            {
                int wave = _eventWaves[i];
                if (i >= _resolvedEvents)
                {
                    Require(wave > Wave || wave == Wave && Phase == "draw");
                    continue;
                }
                Require(wave <= Wave);
                int id = _eventIds[i];
                int choice = reader.ReadByte();
                Require(choice == byte.MaxValue || choice < OfferCount(id) - 1);
                _eventDecisions[i] = choice;
                if (choice != byte.MaxValue) RestoreEncounterEffect(id, choice, wave);
            }

            _specialUsed = (SiegePotion)reader.ReadByte();
            if (_specialUsed == SiegePotion.None) return;
            Require(IsSpecial(_specialUsed) && !SpecialsBlocked && !HasPendingEvent);
            _specialSlot = reader.ReadByte();
            _specialTarget = reader.ReadByte();
            _specialChoice = reader.ReadSByte();
            Require(_specialSlot < _potions.Length && _potions[_specialSlot] == SiegePotion.None && _specialTarget < 5);
        }

        // Immediate outcomes (income, summons, purchases and HP) are already in the snapshot.
        // Only derive time-limited rules and the extra enemy count. Do not spend or grant anything.
        private void RestoreEncounterEffect(int id, int choice, int wave)
        {
            if (id < 7 && !WinsEncounter(id, wave) || id is >= 7 and <= 12 && WinsEncounter(id, wave)) return;
            int until = wave + _balance.EventDuration - 1;
            switch (id)
            {
                case 4: SetMarketModifier(-1, wave); break;
                case 6:
                    EggHatched = wave + _balance.HatchDelay == Wave;
                    if (wave + _balance.HatchDelay > Wave) _hatchWave = wave + _balance.HatchDelay;
                    break;
                case 7: _bonusEnemyWave = wave; break;
                case 9: _healTaxUntil = until; break;
                case 10:
                    if (choice == 0) _curseUntil = until;
                    else _healLockUntil = until;
                    break;
                case 11: SetMarketModifier(1, wave); break;
                case 12: _sealUntil = until; break;
                case 14 or 15 or 18 or 21 when choice == 0:
                    var r = EncounterRoll(wave, id);
                    bool lucky = r.Pick(2) == 0;
                    if (id == 14 && !lucky) _bonusEnemyWave = wave;
                    if (id == 15 && r.Pick(4) == 3 || id == 21 && !lucky) _curseUntil = until;
                    if (id == 18)
                    {
                        _coinWave = wave;
                        _coinPercent = lucky ? _balance.CoinBoost : _balance.CoinPenalty;
                    }
                    break;
            }
        }

        private void RestoreEditedHand(int mask)
        {
            if (HasPendingEvent) Require(mask == 0);
            if (_specialUsed != SiegePotion.None)
            {
                Require(mask == 31);
                string result = SpecialResult(_specialUsed, _specialTarget, _specialChoice);
                Require(result != null);
                ApplySpecialCards(_specialUsed, _specialTarget, _specialChoice, result);
            }
            if (mask == 31 && Phase == "draw")
                Require(!SpecialsBlocked && (_specialUsed != SiegePotion.None || HasSpecialInBag()));
        }
    }
}
