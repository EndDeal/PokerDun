using UnityEngine;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const int DifficultiesPerPage=3;
        private int _difficultyPage;
        private bool _difficultyIntroSeen;
        private readonly Flipbook[] _portraitsBySlot=new Flipbook[DifficultiesPerPage];
        private readonly bool[] _animatedSlot=new bool[DifficultiesPerPage];

        private void AnimateDifficulty()
        {
            for (int i=0;i<DifficultiesPerPage;i++)
            {
                var actor=_portraitsBySlot[i];
                if (_animatedSlot[i] && actor.View && actor.View.isActiveAndEnabled)
                    actor.Loop(Time.unscaledTime*.76f+i*.32f);
            }
        }
        private int DifficultyPages => (_data.DifficultyLife.Length+DifficultiesPerPage-1)/DifficultiesPerPage;

        // Art direction only. Unlocking, stats and the selected level stay in the existing run flow.
        private static readonly (string tint,string lead,string left,string right)[] DifficultyArt =
        {
            ("#86F0C2","knight",null,null),
            ("#93CEFF","guard","knight","mage"),
            ("#FFA477","raider","bomber","bastion"),
            ("#FF8886","bomber","mage","mage"),
            ("#E3A7FF","mage","bomber","raider"),
            ("#FFB76C","bastion","guard","guard"),
            ("#FF8FAD","raider","raider","raider"),
            ("#E8AAFF","king","bomber","mage"),
            ("#FFC678","midboss","bastion","bastion"),
            ("#FFA58F","king","raider","bastion"),
            ("#CCAEFF","midboss","bomber","bomber"),
            ("#FF90AF","finalboss","raider","raider"),
            ("#FFD377","finalboss","king","midboss")
        };

        private void TurnDifficulty(int step)
        {
            int page=_difficultyPage+step;
            if (!_difficultyOpen || _run!=null || page<0 || page>=DifficultyPages) return;
            _difficultyPage=page;
            _protectUntil=Time.unscaledTime+.15f;
            Redraw();
        }

        private void DifficultyPage()
        {
            // Browsing a fresh profile needs no saved flag. A run or a record already implies a prior visit.
            bool intro=!_difficultyIntroSeen && _difficultyPage==0 && _codex.HighestDifficulty==0 &&
                _history.Records.Count==0 && !HasResume && _retryOpening==null;
            var panel=ArchivePanel("난이도 선택",intro ? "50라운드에서 승리하면 다음 난이도가 열려요." : null);
            var row=Pic(panel,null,774,440,1248,550,"#00000000");
            row.name="DifficultyRow";
            row.GetComponent<UnityEngine.UI.Image>().raycastTarget=true;
            // The shared drag adapter cancels the original card click at drag start, even at a page edge.
            var swipe=row.gameObject.AddComponent<SiegeFormationInput>();
            swipe.End=e=>
            {
                e.eligibleForClick=false;
                if (!row || !row.gameObject.activeInHierarchy ||
                    e.button!=UnityEngine.EventSystems.PointerEventData.InputButton.Left) return;
                var camera=e.pressEventCamera;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(row,e.pressPosition,camera,out var from) ||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(row,e.position,camera,out var to)) return;
                Vector2 delta=to-from;
                if (Mathf.Abs(delta.x)>=90 && Mathf.Abs(delta.x)>Mathf.Abs(delta.y)*1.4f)
                    TurnDifficulty(delta.x<0 ? 1 : -1);
            };
            // The last page ends at Hell 10 and borrows the preceding two cards.
            int first=Mathf.Min(_difficultyPage*DifficultiesPerPage,_data.DifficultyLife.Length-DifficultiesPerPage);
            for (int slot=0;slot<DifficultiesPerPage;slot++) DifficultyCard(row,first+slot,slot);
            DifficultyArrow(panel,-1,_difficultyPage>0);
            DifficultyArrow(panel,1,_difficultyPage+1<DifficultyPages);
            ArchiveTitle(panel,774,768,658,156);
            Label(panel,$"{_difficultyPage+1}/{DifficultyPages}쪽",774,768,143,55,30,Gold).name="DifficultyRange";
            _difficultyIntroSeen=true;
        }

        private void DifficultyArrow(RectTransform panel,int step,bool enabled)
        {
            var button=Pic(panel,"Button",774+step*678,440,104,148);
            Click(button,step<0 ? "이전 난이도" : "다음 난이도",()=>TurnDifficulty(step),enabled);
            Label(button,step<0 ? "<" : ">",52,73,76,90,50,enabled ? Gold : "#8F809C",true);
        }

        private void DifficultyCard(RectTransform row,int level,int slot)
        {
            bool open=level<=_codex.HighestDifficulty, current=level==_difficulty;
            string title=DifficultyName(level);
            var art=DifficultyArt[level];
            float x=624+(slot-1)*416;
            if (current) Halo(row,x,275,518,656,"#FFB94E9A");
            var card=Pic(row,"RelicFrame",x,275,384,536,open ? "#FFFFFF" : "#C6B8DD");
            Click(card,title,()=>StartDifficulty(level),open);
            Label(card,title,192,63,318,61,41,art.tint,true);

            // Crop a stretch of the existing skyline without squashing the whole battlefield.
            string key="DifficultySky"+slot;
            if (!_sprites.TryGetValue(key,out var sky))
            {
                var court=Art("BattleCourt").texture;
                var bounds=new Rect(110+slot*246,court.height-146,162,146);
                sky=Sprite.Create(court,bounds,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                _sprites.Add(key,sky);
            }
            Pic(card,null,192,250,328,296,art.tint+"A0");
            Pic(card,key,192,250,324,292,art.tint);
            Halo(card,192,244,297,250,art.tint+"77");
            SiegeInlay.Place(card,SiegeInlay.Motif.Gate,192,250,324,292,Ink(art.tint));
            if (level==DifficultyArt.Length-1)
                SiegeInlay.Place(card,SiegeInlay.Motif.Eclipse,192,192,194,170,Ink(art.tint));
            var shadow=Pic(card,null,192,360,181,25,"#100B1ECC");
            shadow.GetComponent<UnityEngine.UI.Image>().sprite=Footprint();
            if (art.left!=null)
            {
                Pic(card,"Units/"+art.left,94,282,136,136,"#CFBEE3",0);
                Pic(card,"Units/"+art.right,290,282,136,136,"#CFBEE3",0);
            }
            var lead=Pic(card,null,192,241,250,250,open ? "#FFFFFF" : "#D6C8E2");
            lead.name="DifficultyLead";
            _portraitsBySlot[slot]=new Flipbook(lead.GetComponent<UnityEngine.UI.Image>(),Strip("Idle/"+art.lead));
            _animatedSlot[slot]=open;
            if (open)
            {
                CardAction(card,192,451,316,88,true);
                for (int s=-1;s<=1;s+=2)
                    Pic(card,null,192+s*92,451,10,10,"#402239").localRotation=Quaternion.Euler(0,0,45);
                Label(card,"시작",192,451,276,54,33,"#291C33",true);
            }
            else
            {
                var bar=Node(card,"DifficultyRibbon",192,451,316,70);
                SiegeInlay.Ribbon(bar,Ink("#171126"),Ink("#836C92"));
                Pic(card,null,66,442,22,23,Lilac);
                Pic(card,null,66,444,12,14,"#110E20");
                Pic(card,null,66,459,34,24,Lilac);
                Pic(card,null,66,458,6,10,"#342740");
                Label(card,DifficultyName(level-1)+" 승리 시 해금",217,451,258,54,25,White);
            }
        }
    }
}
