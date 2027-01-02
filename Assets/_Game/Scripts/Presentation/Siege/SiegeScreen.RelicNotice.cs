using System.Collections.Generic;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private sealed class NoticeSlot
        {
            public int Id=-1;
            public float Start;
            public CanvasGroup Fade;
            public Image Icon, Accent;
            public TextMeshProUGUI Title, Effect;
        }

        private const float NoticeSeconds=1.85f;
        private readonly NoticeSlot[] _noticeSlots={ new(),new(),new() };
        private readonly List<(int Id,float At)> _waitingNotices=new(6);
        private readonly HashSet<int> _announcedModifiers=new();
        private RectTransform _noticePanel;
        private SiegeRun _returnNotice;
        private string _noticePhase;
        private int _noticeWave;
        private float _noticeHoldAt=-1;
        private float NoticeClock => _noticeHoldAt>=0 ? _noticeHoldAt : _fxTime;

        // Only the text queue waits. Effects and simulation events still fire at the hit.
        private void HoldKingNotices()
        {
            _noticeHoldAt=_fxTime;
            foreach (var slot in _noticeSlots)
                if (slot.Fade) slot.Fade.gameObject.SetActive(false);
        }

        private void ResumeKingNotices()
        {
            if (_noticeHoldAt<0) return;
            float elapsed=_fxTime-_noticeHoldAt;
            _noticeHoldAt=-1;
            foreach (var slot in _noticeSlots)
                if (slot.Id>=0) slot.Start+=elapsed;
            for (int i=0;i<_waitingNotices.Count;i++)
            {
                var queued=_waitingNotices[i];
                _waitingNotices[i]=(queued.Id,queued.At+elapsed);
            }
        }

        private void ClearRelicNotices()
        {
            _noticeHoldAt=-1;
            _waitingNotices.Clear();
            _announcedModifiers.Clear();
            foreach (var slot in _noticeSlots)
            {
                slot.Id=-1;
                slot.Fade=null;
            }
            if (_noticePanel)
            {
                _noticePanel.gameObject.SetActive(false);
                Destroy(_noticePanel.gameObject);
                _noticePanel=null;
            }
        }

        private void SyncRelicNotices()
        {
            if (_noticePhase!=_run.Phase || _noticeWave!=_run.Wave)
            {
                ClearRelicNotices();
                _noticePhase=_run.Phase;
                _noticeWave=_run.Wave;
            }
            if (_returnNotice==null) return;
            if (_returnNotice==_run && _noticePhase=="prepare" && _run.PhoenixUsed)
                EnqueueNotice(39);
            _returnNotice=null;
        }

        // A modifier can be reported by each eligible attack. Explain its first use
        // without implying that subsequent attacks stack another permanent bonus.
        private static bool OngoingModifier(int id) => id is 6 or 19 or 21 or 22 or 24 or 28
            or 33 or 36 or 37 or 38 or 57;

        private void EnqueueNotice(int id)
        {
            // The single flying crown already lands in the HUD next to a battle-long multiplier.
            if (id==9 || _noticePhase is not ("prepare" or "battle")) return;
            if (OngoingModifier(id) && _announcedModifiers.Contains(id)) return;
            foreach (var slot in _noticeSlots)
                if (slot.Id==id && NoticeClock-slot.Start<NoticeSeconds) return;
            foreach (var pending in _waitingNotices)
                if (pending.Id==id) return;
            // Keep up to one follow-up group. Do not replay old hits over a later fight.
            if (_waitingNotices.Count>=2*_noticeSlots.Length) return;
            _waitingNotices.Add((id,NoticeClock));
        }

        private void PresentRelicNotices()
        {
            if (_noticePhase is not ("prepare" or "battle") || _settings || _guide || _noticeHoldAt>=0) return;
            bool battle=_noticePhase=="battle";
            bool hide=!battle && DraggingArmy;
            for (int i=0;i<_noticeSlots.Length;i++)
            {
                var slot=_noticeSlots[i];
                if (slot.Id>=0 && _fxTime-slot.Start>=NoticeSeconds)
                {
                    slot.Id=-1;
                    if (slot.Fade) slot.Fade.gameObject.SetActive(false);
                }
                while (slot.Id<0 && _waitingNotices.Count>0)
                {
                    var entry=_waitingNotices[0];
                    _waitingNotices.RemoveAt(0);
                    if (_fxTime-entry.At>NoticeSeconds+.1f) continue;
                    slot.Id=entry.Id;
                    slot.Start=_fxTime;
                    if (OngoingModifier(slot.Id)) _announcedModifiers.Add(slot.Id);
                    if (slot.Fade) slot.Fade.gameObject.SetActive(false);
                }
                if (slot.Id<0) continue;

                // A HUD redraw (speed, pause, inspector) can destroy the views, not the clock.
                if (!_noticePanel || !_noticePanel.gameObject.activeSelf)
                {
                    _noticePanel=Node(_controls,"RelicNotices",800,450,1600,900);
                    var panel=_noticePanel.gameObject.AddComponent<CanvasGroup>();
                    panel.blocksRaycasts=panel.interactable=false;
                    foreach (var previous in _noticeSlots) previous.Fade=null;
                }
                if (!battle) _noticePanel.anchoredPosition=Vector2.left*_sideRoom;
                if (!slot.Fade) BuildNoticeSlot(slot,i,battle);
                if (!slot.Fade.gameObject.activeSelf)
                {
                    slot.Icon.sprite=Art(Icon(slot.Id));
                    slot.Title.text=Names[slot.Id];
                    slot.Effect.text=NoticeEffect(slot.Id);
                    slot.Accent.color=slot.Title.color=Ink(RelicTint(slot.Id));
                    slot.Fade.gameObject.SetActive(true);
                }
                float remaining=NoticeSeconds-(_fxTime-slot.Start);
                slot.Fade.alpha=hide ? 0 : Mathf.Clamp01(remaining/.24f);
            }
        }

        private void BuildNoticeSlot(NoticeSlot slot,int index,bool battle)
        {
            // Fill the free space below the synergy list first. On long lists
            // put only the overflow between the list and the five-card panel.
            float w=battle ? 432 : 238, h=battle ? 80 : 78;
            float x=240+index*450, y=711;
            if (!battle)
            {
                int railBottom=138+55*(_synergyRail ? _synergyRail.childCount : 0);
                int below=Practice ? 0 : Mathf.Clamp((608-railBottom)/82,0,_noticeSlots.Length);
                x=index<below ? 130 : 331;
                y=index<below ? 569-(below-index-1)*82 : 260+(index-below)*82;
            }
            var box=Node(_noticePanel,"RelicNotice",x,y,w,h);
            slot.Fade=box.gameObject.AddComponent<CanvasGroup>();
            slot.Fade.blocksRaycasts=slot.Fade.interactable=false;
            Pic(box,null,w*.5f,h*.5f,w-12,h,"#100B20FA");
            Pic(box,null,w*.5f,h*.5f,w,h-12,"#21142BF9");
            slot.Accent=Pic(box,null,w*.5f,4,w-16,3).GetComponent<Image>();
            float size=battle ? 56 : 34;
            float left=battle ? 42 : 27, top=battle ? 40 : 25;
            Pic(box,null,left,top,size+4,size+4,"#0C081B");
            slot.Icon=Pic(box,null,left,top,size,size).GetComponent<Image>();
            slot.Icon.name="NoticeIcon";
            slot.Title=Label(box,"",battle ? 251 : 139,battle ? 23 : 24,battle ? 334 : 179,36,23);
            slot.Title.name="NoticeName";
            slot.Effect=Label(box,"",battle ? 251 : 119,battle ? 55 : 56,battle ? 334 : 222,39,battle ? 27 : 24);
            slot.Effect.name="NoticeEffect";
            if (battle) slot.Title.alignment=slot.Effect.alignment=TextAlignmentOptions.Left;
            box.gameObject.SetActive(false);
        }

        private string NoticeEffect(int id)
        {
            var b=_data;
            return id switch
            {
                0 => "레어 1마리 추가",
                1 => "첫 소환 복제",
                2 => "부상자 체력 회복",
                3 => $"아군 사망 · 마력 +{b.LossMana}",
                4 => $"치명상 방어 후 {b.ShieldSeconds:0.#}초 무적",
                5 => "체력이 낮은 적 처치",
                6 => $"공격 속도 +{Percent(b.BannerSpeed-1)}%",
                7 => "강화한 종족 회복",
                8 => "해골 전사 소환",
                >=10 and <=13 => $"{Tribes[id-10]} 1마리 추가",
                14 => "붉은 카드로 회복",
                15 => "흡혈박쥐 소환",
                16 => $"마력 +{FaceManaGain()}",
                17 => "레어 1마리 추가",
                18 => "스트레이트 이상",
                19 => "없는 문양마다 공격력 증가",
                20 => $"처치 시 체력 {Percent(b.RingHeal)}% 회복",
                21 => $"생존자 공격력 +{Percent(b.VeteranAttack-1)}%",
                22 => $"초반 공격 속도 +{Percent(b.DrumSpeed-1)}%",
                23 => "아군 전체 회복",
                24 => $"체력 절반 이하 피해 +{Percent(b.FrenzyAttack-1)}%",
                25 => $"트리플 이상 · 마력 +{b.TripleMana}",
                26 => $"회복비 {b.HealCost-b.DiscountHeal} 할인",
                27 => $"강화비 {b.UpgradeCost-b.DiscountUpgrade} 할인",
                28 => $"마력 보유 · 공격력 +{Percent(b.GreedAttack-1)}%",
                29 => "강철 골렘 소환",
                30 => "첫 소환 승급",
                31 => "전체 회복량 증가",
                32 => "체력 1로 생존",
                33 => "야수 연타 가속",
                34 => "언데드 부활",
                35 => $"치명타 피해 {b.EyeDamage:0.##}배",
                36 => "골렘이 받는 피해 감소",
                37 => $"첫 공격 피해 {b.AxeAttack:0.##}배",
                38 => $"강적에게 피해 +{Percent(b.SpearAttack-1)}%",
                39 => "정비로 복귀",
                >=40 and <=47 => $"첫 소환은 {Tribes[id%4]}",
                48 or 50 => $"마력 +{b.CharmMana}",
                49 or 51 => $"체력 {Percent(b.CharmHeal)}% 회복",
                52 => $"체력 {Percent(b.CharmHeal*2)}% 회복",
                53 => $"마력 +{b.EchoMana}",
                54 => "마지막 아군 회복",
                55 => $"마지막 물약으로 마력 +{b.BottleMana}",
                56 => $"마력 +{b.ColdStreakMana}",
                57 => $"마지막 적에게 +{Percent(b.DuelBonus)}% 피해",
                58 => "첫 물약으로 아군 회복",
                59 => $"선제 공격 피해 {Percent(b.EliteStrikeReduction)}% 감소",
                _ => ""
            };
        }

        private int FaceManaGain()
        {
            int count=0;
            foreach (string card in _run.Cards)
                if (!string.IsNullOrEmpty(card) && "JQK".IndexOf(card[0])>=0) count++;
            return count*_data.FaceMana;
        }
    }
}
