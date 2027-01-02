using System.Collections;
using System.Linq;
using PokerDungeon.Application.Siege;
using PokerDungeon.Domain.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const string ActiveSet="#82EAC8";

        private SiegeRun _setRun;
        private int _setRelicCount, _pendingSetRelic=-1;
        private readonly RectTransform[] _purchasedTags=new RectTransform[2];

        // Called only after a successful purchase, choice or event grant, never from Redraw.
        // Each relic contributes exactly once to each of its two tags.
        private bool CelebrateRelic(int id)
        {
            if (_run==null || _run.Relics.Count==0 || _run.Relics[_run.Relics.Count-1]!=id) return false;
            if (_setRun==_run && _setRelicCount==_run.Relics.Count) return true;
            _setRun=_run;
            _setRelicCount=_run.Relics.Count;
            _pendingSetRelic=-1;
            int best=0;
            foreach (int tag in _data.RelicSynergies[id])
            {
                int count=_run.SynergyCount(tag);
                if (count is 2 or 4 or 6) best=Mathf.Max(best,count);
            }
            if (best==0) return false;
            if (_settings || _guide || _screenRecovery || _paused || _run==_savedRun) return true;
            Fx(best==6 ? "Crown" : best==4 ? "Set4" : "Set2",best==6 ? .22f : best==4 ? .19f : .16f);
            if (!Practice)
            {
                _purchasedTags[0]=_purchasedTags[1]=null;
                _pendingSetRelic=id;
            }
            return true;
        }

        // The purchase command rebuilds its UI synchronously. Decorate the final view once,
        // after layout, without making a new layer above buttons or tutorial pointers.
        private void ShowNewSets()
        {
            int id=_pendingSetRelic;
            _pendingSetRelic=-1;
            if (id<0 || _run==null || _setRun!=_run || _setRelicCount!=_run.Relics.Count ||
                _settings || _guide || _paused || _screenRecovery || _confirmQuit) return;
            // Clear disables old pages before Unity destroys them at frame end.
            RectTransform eventAnchor=null;
            bool outcome=_eventResult!=null;
            if (ShowingAdventure)
            {
                for (int child=_modal.childCount-1;child>=0;child--)
                {
                    var page=_modal.GetChild(child);
                    if (!page.gameObject.activeSelf || page.name!="AdventureEvent") continue;
                    eventAnchor=page.Find(outcome ? "EventOutcome" : "EventSpeech") as RectTransform;
                    break;
                }
            }
            var tags=_data.RelicSynergies[id];
            for (int i=0;i<tags.Length;i++)
            {
                int tag=tags[i], level=_run.SynergyCount(tag);
                if (level is not (2 or 4 or 6)) continue;
                var target=_purchasedTags[i];
                if (eventAnchor)
                {
                    // An elite reward can lead directly into an encounter, with no HUD frame.
                    // In that case only the margins beside the speaker's name are free.
                    target=outcome
                        ? Node(eventAnchor,"EventSet"+tag,60+(i==0 ? -260 : 260),60,228,58)
                        : Node(eventAnchor,"EventSet"+tag,i==0 ? 104 : 898,eventAnchor.sizeDelta.y<150 ? 27 : 39,176,42);
                }
                else if (_synergyRail) target=_synergyRail.Find("Synergy"+tag) as RectTransform;
                if (!target || !target.gameObject.activeInHierarchy) continue;
                var size=target.sizeDelta;
                var mark=Node(target,"SetAchieved"+level,size.x/2,size.y/2,size.x,size.y);
                var fade=mark.gameObject.AddComponent<CanvasGroup>();
                fade.blocksRaycasts=fade.interactable=false;
                string tint=level==6 ? Gold : SynergyColors[tag];
                if (eventAnchor)
                {
                    SiegeInlay.Ribbon(mark,Ink("#22152F"),Ink(tint));
                    Label(mark,$"{SynergyNames[tag]}  {level}세트",size.x/2,size.y/2,size.x-24,40,outcome ? 25 : 21,tint);
                }
                for (int sign=-1;sign<=1;sign+=2)
                {
                    float y=sign<0 ? 2 : size.y-2;
                    Pic(mark,null,size.x/2,y,size.x-12,3,tint);
                    for (int p=0;p<level/2;p++)
                        Pic(mark,null,size.x/2+(p-(level/2-1)*.5f)*15,y,7,7,Gold)
                            .localRotation=Quaternion.Euler(0,0,45);
                }
                StartCoroutine(FadeSetMark(fade,level));
            }
        }

        private static IEnumerator FadeSetMark(CanvasGroup mark,int tier)
        {
            float start=Time.unscaledTime, duration=.96f+tier*.10f;
            while (mark && mark.gameObject.activeInHierarchy)
            {
                float t=(Time.unscaledTime-start)/duration;
                if (t>=1) break;
                mark.alpha=Mathf.SmoothStep(0,1,t*7)*Mathf.SmoothStep(0,1,(1-t)*3);
                yield return null;
            }
            if (mark) Destroy(mark.gameObject);
        }

        // Each tag owns its pointer input. Inspecting it must never choose the parent card.
        private void OfferSynergies(RectTransform card,int id)
        {
            var tags=_data.RelicSynergies[id];
            bool preview=!_run.BoughtRelic && !_run.Relics.Contains(id);
            var button=card.GetComponent<SiegeButton>();
            bool selectable=button.interactable;
            if (preview && !Practice) BindOfferLinks(card,button,id);
            if (_run.IsMarket && preview) BindMarketAction(card,button);
            for (int slot=0;slot<tags.Length;slot++)
            {
                int tag=tags[slot];
                int owned=_run.SynergyCount(tag);
                int after=owned+(preview ? 1 : 0);
                bool unlocked=SiegeHand.SynergyTier(after)>SiegeHand.SynergyTier(owned);
                string ink=unlocked ? Gold : after>=2 ? ActiveSet : Lilac;
                string progress=after switch { 0=>"0/2", 1=>"1/2", 2=>"2세트", 3=>"3/4", 4=>"4세트", 5=>"5/6", _=>"6세트" };
                string trim=selectable ? "#FFD476" : "#BEA789";
                var badge=Pic(card,null,102+202*slot,540,196,62,
                    unlocked ? trim : after>=2 ? "#426D69" : "#59456D");
                badge.name="SynergyTag"+slot;
                if (_pendingSetRelic==id && _run.BoughtRelic) _purchasedTags[slot]=badge;
                Pic(badge,null,98,31,192,58,unlocked ? "#302039" : "#1D162B");
                if (unlocked)
                {
                    // Keep each crest over its own tag. Both remain visible on a double completion.
                    var seal=Node(card,"OfferSeal"+slot,slot==0 ? 60 : 346,67,76,108);
                    SiegeOfferSeal.Draw(seal,after,Ink(SynergyColors[tag]),Ink(trim));
                    string key=SynergyGlyph(tag);
                    Pic(seal,key,38,37,50,50,selectable ? White : "#BEB4C5");
                    var shade=card.Find("OfferDim");
                    if (shade) seal.SetSiblingIndex(shade.GetSiblingIndex());
                    Pic(badge,null,146,31,94,56,trim).name="NextTier"+after;
                    Pic(badge,null,100,31,16,16,trim).localRotation=Quaternion.Euler(0,0,45);
                    Pic(badge,null,146,6,91,4,selectable ? "#FFF0AD" : "#D6C4AB");
                }
                else Pic(badge,null,98,31,2,23,ink+"55");
                string nameColor=_run.IsMarket && !unlocked ? "#DFD4E8" : SynergyColors[tag];
                Label(badge,SynergyNames[tag],53,31,89,43,26,nameColor).name="SynergyName";
                Label(badge,progress,146,31,88,43,unlocked ? 28 : 26,unlocked ? "#371E2C" : ink,true).name="SynergyProgress";
                string info=preview ? OfferSetInfo(tag,owned,after,ink) : SetSummary(tag,owned);
                Tip(badge,()=>info,kind:TipKind.OfferSet);
            }
        }

        private static string SynergyGlyph(int tag) => tag<4 ? "Relics/Suit"+tag : "Synergy"+tag;

        private string OfferSetInfo(int tag,int owned,int after,string ink)
        {
            int active=SiegeHand.SynergyTier(after);
            string state=after==1 ? "1개 더 필요" : active==after ? $"{active}세트 발동" : $"{active}세트 유지";
            return $"<color={SynergyColors[tag]}>{SynergyNames[tag]}</color>   {owned}개 → {after}개   <color={ink}>{state}</color>\n"+
                SetTiers(tag,active,ink);
        }

        private string SetSummary(int tag,int count) =>
            $"<color={SynergyColors[tag]}>{SynergyNames[tag]}   {count}개</color>\n"+
            SetTiers(tag,SiegeHand.SynergyTier(count),Gold);

        private string SetTiers(int tag,int active,string ink)
        {
            string Row(int tier) => SetLine(tag,tier,$"{tier}세트",active==tier ? ink : Lilac,active!=tier);
            return Row(2)+"\n"+Row(4)+"\n"+Row(6);
        }

        private void ActiveSynergies()
        {
            // Sort active sets first. Pips distinguish tiers even without colour.
            var tags=Enumerable.Range(0,SynergyNames.Length).Where(t=>_run.SynergyCount(t)>0)
                .OrderByDescending(t=>Mathf.Min(6,_run.SynergyCount(t))).ToArray();
            _synergyRail=Node(_controls,"SynergyList",104,348,198,444);
            for(int row=0;row<tags.Length;row++)
            {
                int tag=tags[row], count=_run.SynergyCount(tag);
                int level=SiegeHand.SynergyTier(count);
                bool active=level>=2, full=level==6;
                string tint=full ? Gold : active ? SynergyColors[tag] : "#DFD4E8";
                var hit=Pic(_synergyRail,null,99,28+row*55,198,52,active ? "#130D21F5" : "#1B132AEA");
                hit.name="Synergy"+tag;
                string glyph=SynergyGlyph(tag);
                Pic(hit,glyph,23,22,tag<4 ? 40 : 42,tag<4 ? 40 : 42,active ? "#FFFFFF" : "#D9CFE7");
                var badge=Pic(hit,null,36,37,26,26,active ? "#24142B" : "#141123");
                Label(badge,count.ToString(),13,13,26,26,21,active ? "#FFEAB9" : "#D9D2E6").name="Count";
                Label(hit,SynergyNames[tag],80,25,61,38,20,tint).name="SynergyRow"+tag;
                // The number on the icon is owned. Only the highest completed threshold is active.
                void Tier(int tier,int x)
                {
                    bool selected=tier==level;
                    if (selected)
                    {
                        Pic(hit,null,x,26,23,31,tint).name="ActiveTier"+tier;
                        Pic(hit,null,x,26,27,23,tint);
                    }
                    Label(hit,tier.ToString(),x,25,27,34,21,selected ? "#1B1225" :
                        tier<level ? "#E8C684" : "#BBB1CD").name="Tier"+tier;
                }
                Tier(2,131);
                Tier(4,157);
                Tier(6,183);
                string info=SetSummary(tag,count);
                Tip(hit,()=>info);
            }
        }

        private string OwnedRelicInfo(int id,int grade)
        {
            string text=$"<color={GradeColors[grade]}>{Names[id]}    {Grades[grade]}</color>\n{RelicCopy(id)}";
            if (id==39 && _run.PhoenixUsed)
                text=$"<color={GradeColors[grade]}>{Names[id]}    {Grades[grade]}</color>\n이번 판에 이미 사용했습니다.";
            foreach (int tag in _data.RelicSynergies[id])
            {
                int count=_run.SynergyCount(tag);
                string name=SynergyNames[tag];
                string color=SynergyColors[tag];
                if (count<2)
                {
                    text+="\n"+SetLine(tag,2,$"{name} {count}/2",color,true);
                    continue;
                }
                int tier=SiegeHand.SynergyTier(count);
                text+="\n"+SetLine(tag,tier,$"{name} {count}개",color);
                if (tier<6) text+="\n"+SetLine(tag,tier+2,$"다음 {tier+2}세트",Lilac,true);
            }
            return text;
        }

        private string SetLine(int tag,int tier,string prefix,string color,bool upcoming=false)
        {
            string value=SynergyEffect(tag,tier,_data);
            string effectColor=upcoming ? "#C5B8D8" : White;
            return $"<size=92%><color={color}>{prefix}</color>  <color={effectColor}>{value}</color></size>";
        }
    }
}
