using PokerDungeon.Application.Siege;
using UnityEngine;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const string CosmeticKey="PokerDungeon.Siege.Cosmetics.v1";
        private const int LegacyOptions=13; // Unset plus the original twelve awards.
        private const int ExtendedPair=1<<16;
        private int _cosmeticPreview=-1;
        private bool _cosmeticsLoaded, _cosmeticSaveFailed;
        private int EquippedTitle { get; set; } = -1;
        private int EquippedBack { get; set; } = -1;

        // The order matches SiegeAchievements. A discovered reward needs no claim flag.
        private static readonly (string Title,string Back,string Accent,string Cloth)[] Regalia =
        {
            ("첫 계약자","찢어진 계약서","#FFCB7C","#763734"),
            ("마물 학자","붉은 마도서","#FF9373","#86223D"),
            ("왕국의 눈","태양 휘장","#FFE266","#97502B"),
            ("보물 감정가","왕실 인장","#FFAB97","#853258"),
            ("야수의 왕","장미 하트","#FF8B9C","#A02451"),
            ("영혼 인도자","비취 클로버","#68FFCC","#176657"),
            ("강철 파수꾼","황금 다이아","#FFCE65","#935512"),
            ("심연의 그림자","자수정 스페이드","#DAA7FF","#642697"),
            ("왕관 추적자","은빛 초승달","#86DCFF","#1D4775"),
            ("마왕성의 주인","마왕의 금고","#FFE181","#8B4122"),
            ("지옥의 길잡이","황혼의 모래시계","#AEB7FF","#37378A"),
            ("지옥의 개척자","지옥의 왕관","#FFD572","#931A34"),
            ("전선의 방패","청동 방패","#A7EED7","#17675E"),
            ("불굴의 용사","불사조의 깃","#FFA883","#A43723"),
            ("살아 있는 전설","꺼지지 않는 불","#FFE289","#754428"),
            ("패의 지배자","오색 프리즘","#F2B6FF","#592496")
        };

        private static string CosmeticTitle(int id) => (uint)id<Regalia.Length ? Regalia[id].Title : "";
        private static string CosmeticIcon(int id) => id switch
        {
            0 => "TornCard", 1 => "CodexBook", 2 => "Synergy4", 3 => "MerchantSeal",
            >=4 and <8 => Icon(40+id-4), 8 => "Synergy5", 9 => "Synergy7",
            10 => "Synergy6", 11 => Icon(9), 12 => Icon(59), 13 => Icon(39),
            14 => Icon(54), _ => Icon(30)
        };

        private static bool CanWear(int id,SiegeAchievements book) =>
            id==-1 || ((uint)id<SiegeAchievements.Count && book[id].Complete);

        // Keep all 169 old codes. New combinations use two independent bytes so adding
        // a future reward cannot change the meaning of a saved title or back.
        private static int PackCosmetics(int title,int back) =>
            title+1<LegacyOptions && back+1<LegacyOptions ? (title+1)*LegacyOptions+back+1 :
            ExtendedPair | ((title+1)<<8) | (back+1);

        private void LoadCosmetics()
        {
            if (_cosmeticsLoaded) return;
            _cosmeticsLoaded=true;
            RestoreCosmetics(UnityEngine.Application.isBatchMode ? 0 : PlayerPrefs.GetInt(CosmeticKey,0));
        }

        private void RestoreCosmetics(int saved)
        {
            int title=-1, back=-1;
            if ((uint)saved<LegacyOptions*LegacyOptions)
            {
                title=saved/LegacyOptions-1;
                back=saved%LegacyOptions-1;
            }
            else if ((saved>>16)==1)
            {
                title=((saved>>8)&255)-1;
                back=(saved&255)-1;
            }
            var book=new SiegeAchievements(_codex,_data);
            EquippedTitle=CanWear(title,book) ? title : -1;
            EquippedBack=CanWear(back,book) ? back : -1;
        }

        private void WearCosmetics(int title,int back)
        {
            if (_run!=null || !_codexOpen || _section!=3) return;
            var book=new SiegeAchievements(_codex,_data);
            if (!CanWear(title,book) || !CanWear(back,book)) return;
            _cosmeticSaveFailed=false;
            if (!UnityEngine.Application.isBatchMode)
            {
                try
                {
                    PlayerPrefs.SetInt(CosmeticKey,PackCosmetics(title,back));
                    PlayerPrefs.Save();
                }
                catch (PlayerPrefsException)
                {
                    _cosmeticSaveFailed=true;
                    Redraw();
                    return;
                }
            }
            EquippedTitle=title;
            EquippedBack=back;
            Redraw();
        }

        private void DrawCosmeticBack(RectTransform parent,int id,float x,float y,float width,float height)
        {
            CosmeticBack(parent,id,x,y,width,height);
        }

        private RectTransform CosmeticBack(RectTransform parent,int id,float x,float y,float width,float height)
        {
            var back=Pic(parent,"Back",x,y,width,height);
            if ((uint)id>=Regalia.Length) return back;
            var style=Regalia[id];
            var trim=Node(back,"BackInlay",width*.5f,height*.5f,width,height);
            trim.gameObject.AddComponent<SiegeBackInlay>().Configure(id,Ink(style.Accent),Ink(style.Cloth));
            float side=Mathf.Min(width*.46f,height*.34f);
            Pic(back,CosmeticIcon(id),width*.5f,height*.5f,side,side).name="BackEmblem"+id;
            return back;
        }

        private void TitleInsignia(RectTransform title,int y)
        {
            int id=EquippedTitle>=0 ? EquippedTitle : EquippedBack;
            string caption=EquippedTitle>=0 ? CosmeticTitle(id) : Regalia[id].Back+" 뒷면";
            var badge=Pic(title,null,800,y,428,64,"#170E27F5");
            Click(badge,"TitleInsignia",()=>{
                _codexOpen=true;
                _section=3;
                SetFilter(-1,-1,id);
            });
            string accent=Regalia[id].Accent;
            for(int side=-1;side<=1;side+=2)
            {
                Pic(badge,null,214,32+side*30,412,2,"#95634A");
                Pic(badge,null,214+side*210,32,12,12,accent).localRotation=Quaternion.Euler(0,0,45);
            }
            if (EquippedBack>=0) DrawCosmeticBack(badge,EquippedBack,45,32,37,52);
            else Pic(badge,CosmeticIcon(id),45,32,42,42);
            Label(badge,caption,222,32,300,50,28,accent).name="EquippedTitle";
            Label(badge,">",392,32,30,42,24,Gold);
        }

        private void CosmeticRewards(SiegeAchievements achievements)
        {
            int id=_cosmeticPreview;
            var reward=Regalia[id];
            bool unlocked=achievements[id].Complete;
            bool title=EquippedTitle==id, back=EquippedBack==id;
            Pic(_detail,null,270,338,516,656,"#2D213B");
            ArchiveTitle(_detail,270,52,462,210);
            Label(_detail,"업적 보상",270,52,196,48,30,Gold);
            Pic(_detail,null,270,215,474,253,ArchiveInk);
            DrawCosmeticBack(_detail,id,133,215,156,218);
            Label(_detail,"칭호",377,134,228,42,23,Lilac);
            Label(_detail,reward.Title,377,178,260,56,29,reward.Accent).name="RewardTitle";
            ArchiveRule(_detail,377,216,190);
            Label(_detail,"카드 뒷면",377,252,231,44,23,Lilac);
            Label(_detail,reward.Back,377,296,256,56,28,White).name="RewardBack";
            string hint=_cosmeticSaveFailed ? "저장 실패   다시 시도해 주세요" :
                unlocked ? "칭호와 뒷면은 따로 장착 가능" : "업적 달성 시 해금";
            Label(_detail,hint,270,369,492,46,23,_cosmeticSaveFailed ? "#FFACA2" :
                unlocked ? AchievementGreen : Gold).name="RewardHint";
            ButtonAt(_detail,title ? "칭호 해제" : "칭호 장착",149,439,226,84,
                ()=>WearCosmetics(title ? -1 : id,EquippedBack),unlocked,title ? Lilac : Gold,26).name="WearTitle";
            ButtonAt(_detail,back ? "뒷면 해제" : "뒷면 장착",391,439,226,84,
                ()=>WearCosmetics(EquippedTitle,back ? -1 : id),unlocked,back ? Lilac : Gold,26).name="WearBack";
            string currentTitle=EquippedTitle>=0 ? CosmeticTitle(EquippedTitle) : "칭호 없음";
            string currentBack=EquippedBack>=0 ? Regalia[EquippedBack].Back : "기본 뒷면";
            Label(_detail,$"장착 중   {currentTitle} · {currentBack}",270,519,492,48,22,White).name="WornPair";
            ButtonAt(_detail,"기본 복원",149,597,226,80,()=>WearCosmetics(-1,-1),
                EquippedTitle>=0 || EquippedBack>=0,White,25).name="RestoreCosmetics";
            ButtonAt(_detail,"유물 해금",391,597,226,80,()=>{ _cosmeticPreview=-1; Redraw(); },
                true,White,25).name="ShowRelicGoals";
        }
    }
}
