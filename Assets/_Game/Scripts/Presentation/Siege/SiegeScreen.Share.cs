using System;
using PokerDungeon.Application.Siege;
using UnityEngine;
using UnityEngine.Rendering;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const int ShareWidth=1280, ShareHeight=720;
        private SiegeRecord _shareRecord, _savedShareRecord;
        private Texture2D _shareImage;
        private string _shareLocation, _shareMessage;

        private void ResultShare(RectTransform parent, SiegeRecord record, float x, float y)
        {
            ButtonAt(parent,"결과 공유",x,y,276,100,()=>OpenShare(record),record!=null,Gold,28);
        }

        private void OpenShare(SiegeRecord record)
        {
            if (record==null || _shareRecord!=null || _run==null || Practice ||
                _run.Phase is not ("won" or "lost")) return;
            _shareRecord=record;
            _shareMessage=null;
            if (_savedShareRecord!=record) _shareLocation=null;
            try
            {
                _shareImage=RenderShare(record);
                if (_shareLocation!=null && !SiegeResultImage.Available(_shareLocation)) _shareLocation=null;
            }
            catch (Exception error)
            {
                TraceState("result-image "+error.GetType().Name);
                _shareMessage="그림 생성 실패   닫고 다시 열어 주세요.";
            }
            _protectUntil=Time.unscaledTime+.18f;
            Redraw();
        }

        private void ReleaseShare()
        {
            if (_shareImage) Destroy(_shareImage);
            _shareImage=null;
            _shareRecord=null;
            _shareMessage=null;
        }

        private void CloseShare()
        {
            if (_shareRecord==null) return;
            ReleaseShare();
            _protectUntil=Time.unscaledTime+.18f;
            Redraw();
        }

        private bool DrawShare()
        {
            if (_shareRecord==null) return false;
            Shade();
            var panel=Pic(_modal,"Panel",800,450,1248,872);
            panel.name="ResultShare";
            Dialog(panel,1);
            if (_shareImage)
            {
                var preview=Node(panel,"SharePreview",624,357,1168,657);
                var image=preview.gameObject.AddComponent<UnityEngine.UI.RawImage>();
                image.texture=_shareImage;
                image.raycastTarget=false;
            }
            else Label(panel,"결과 그림",624,365,960,100,42,Gold);
            bool saved=_shareLocation!=null;
            string hint=_desktop ? "" :
                "공유하면 그림도 기기에 저장돼요.";
            Label(panel,_shareMessage ?? (saved ? SiegeResultImage.SavedMessage : hint),
                624,724,1160,55,27,White).name="ShareMessage";
            ButtonAt(panel,saved ? "저장 완료" : "그림 저장",_desktop ? 198 : 247,792,
                _desktop ? 266 : 356,84,()=>ShareAction(false),_shareImage && !saved,Gold);
            if (_desktop)
            {
                ButtonAt(panel,"그림 복사",482,792,266,84,CopyShare,_shareImage,Gold);
                ButtonAt(panel,"저장 위치",766,792,266,84,()=>ShareAction(true),saved,White);
            }
            else ButtonAt(panel,"공유",624,792,356,84,()=>ShareAction(true),_shareImage,Gold);
            ButtonAt(panel,"닫기",_desktop ? 1050 : 1001,792,_desktop ? 266 : 356,84,CloseShare,true,White);
            return true;
        }

        private void ShareAction(bool open)
        {
            if (!_shareImage || _shareRecord==null || UnityEngine.Application.isBatchMode) return;
            try
            {
                if (_shareLocation!=null && !SiegeResultImage.Available(_shareLocation))
                    _shareLocation=null;
                if (_shareLocation==null)
                {
                    _shareLocation=SiegeResultImage.Save(_shareImage.EncodeToPNG());
                    _savedShareRecord=_shareRecord;
                }
                _shareMessage=SiegeResultImage.SavedMessage;
                if (open) SiegeResultImage.Open(_shareLocation);
            }
            catch (Exception error)
            {
                TraceState("result-save "+error.GetType().Name);
                _shareMessage=_shareLocation==null ? "저장 실패   저장 공간을 확인하세요." :
                    _desktop ? "그림은 저장했지만 폴더를 열지 못했어요." : "그림은 저장했지만 공유 창을 열지 못했어요.";
            }
            _protectUntil=Time.unscaledTime+.32f;
            Redraw();
        }

        private void CopyShare()
        {
            if (!_shareImage || _shareRecord==null || UnityEngine.Application.isBatchMode) return;
            try
            {
                SiegeResultImage.Copy(_shareImage);
                _shareMessage="그림 복사 완료";
            }
            catch (Exception error)
            {
                TraceState("result-copy "+error.GetType().Name);
                _shareMessage="복사 실패   그림을 저장해 주세요.";
            }
            Redraw();
        }

        // The frame buffer of the game, notifications and touch indicators are never read.
        // One fixed-size image backs both the preview and every subsequent export.
        private Texture2D RenderShare(SiegeRecord record)
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) throw new NotSupportedException();
            var previous=RenderTexture.active;
            var target=RenderTexture.GetTemporary(ShareWidth,ShareHeight,24);
            var camera=new GameObject("ResultCamera").AddComponent<Camera>();
            var canvas=new GameObject("ResultCanvas",typeof(Canvas)).GetComponent<Canvas>();
            Texture2D frame=null;
            try
            {
                camera.enabled=false;
                camera.orthographic=true;
                camera.orthographicSize=ShareHeight*.5f;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Ink(ArchiveInk);
                camera.cullingMask=1<<31;
                camera.targetTexture=target;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;
                canvas.planeDistance=1;
                var card=Node((RectTransform)canvas.transform,"ShareCard",0,0,ShareWidth,ShareHeight);
                card.anchoredPosition=Vector2.zero;
                DrawShareCard(card,record);
                foreach (var node in canvas.GetComponentsInChildren<Transform>()) node.gameObject.layer=31;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                frame=new Texture2D(ShareWidth,ShareHeight,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,ShareWidth,ShareHeight),0,0,false);
                frame.Apply(false,false);
                return frame;
            }
            catch
            {
                if (frame) Destroy(frame);
                throw;
            }
            finally
            {
                canvas.gameObject.SetActive(false);
                camera.targetTexture=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Destroy(canvas.gameObject);
                Destroy(camera.gameObject);
            }
        }

        private void DrawShareCard(RectTransform card, SiegeRecord record)
        {
            Pic(card,"Title",640,360,1280,720);
            ArchiveTitle(card,640,70,810,388);
            Label(card,"POKER DUNGEON",640,70,385,63,35,Gold,true);
            var result=Label(card,record.Won ? "승리" : "패배",640,169,480,148,98,
                record.Won ? "#FFE395" : "#FF9B92",true);
            result.outlineColor=Ink("#2A1932");
            result.outlineWidth=.18f;
            string wave=DifficultyName(record.Difficulty)+"     "+record.Wave+"라운드";
            Label(card,wave,640,269,668,68,42,White,true);
            var band=Pic(card,"Panel",640,447,1172,236,"#FFFFFFF5");
            Pic(band,null,586,118,2,160,ArchiveBrass);
            ShareFighter(band,record.Mvp,0,true);
            ShareFighter(band,record.LongestSurvivor,566,false);
            string rank=record.BestHandRank>=0 && record.BestHandRank<Ranks.Length ?
                Ranks[record.BestHandRank] : "기록 없음";
            Label(card,"최고 족보",302,606,438,45,26,Gold);
            Label(card,rank,302,653,460,65,35,White,true);
            Label(card,"소환",703,606,245,45,26,Gold);
            Label(card,$"{record.Fighters.Length}마리",703,653,245,65,35,White,true);
            Label(card,"유물",1012,606,245,45,26,Gold);
            Label(card,$"{record.Relics.Length}개",1012,653,245,65,35,White,true);
        }

        private void ShareFighter(RectTransform band, SiegeFighterRecord fighter, int left, bool mvp)
        {
            int center=left+(fighter==null ? 303 : 376);
            Label(band,mvp ? "MVP" : "최장 생존",center,55,359,51,30,Gold,true);
            if (fighter==null)
            {
                Label(band,"기록 없음",center,139,400,70,33,Lilac);
                return;
            }
            Pic(band,"Units/"+fighter.Key,left+122,118,156,156,"#FFFFFF",0);
            Label(band,UnitName(fighter.Key),center,115,366,65,38,GradeColors[UnitGrade(fighter.Key)],true);
            string value=mvp ? $"기여도 {fighter.Contribution:N0}" : $"{fighter.BestSurvival}라운드 연속";
            Label(band,value,center,175,370,58,30,White);
        }
    }
}
