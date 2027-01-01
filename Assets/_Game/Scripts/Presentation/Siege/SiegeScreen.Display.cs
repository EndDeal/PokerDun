using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen
    {
        private const string DisplayKey = "PokerDungeon.Siege.DisplayMode.v1";
        private static readonly FullScreenMode[] DisplayModes =
        {
            FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed, FullScreenMode.FullScreenWindow
        };
        private static readonly string[] ModeNames = { "전체화면", "창 모드", "테두리 없는 창 모드" };
        private int _displayMode, _lastFullscreen;
        private float _settleDisplay;
        private RectTransform _topBar, _strip, _tray, _actions, _dialog;
        private float _dialogScale = 1, _uiScale = 1;
        private TextMeshProUGUI _resolution;
        private bool _displayReady, _saveDisplay, _waitingForFocus, _switching;
        private int _focusedFrames;
        private int _reportedMode = -1;
        private Vector2Int _windowSize;

        private static int DisplayIndex(FullScreenMode mode) =>
            mode == FullScreenMode.ExclusiveFullScreen ? 0 : mode == FullScreenMode.Windowed ? 1 : 2;

        private void StartDisplay()
        {
            if (!_desktop || UnityEngine.Application.isEditor || UnityEngine.Application.isBatchMode ||
                UnityEngine.Application.platform != RuntimePlatform.WindowsPlayer) return;
            _displayReady = true;
            // Respect an explicit window size used by a launcher or the smoke test.
            bool overridden = System.Array.Exists(System.Environment.GetCommandLineArgs(), arg =>
                arg is "-screen-fullscreen" or "-screen-width" or "-screen-height" or "-window-mode" or "-popupwindow");
            int saved = PlayerPrefs.GetInt(DisplayKey, 0);
            _displayMode = overridden ? DisplayIndex(Screen.fullScreenMode) : saved is >= 0 and <= 2 ? saved : 0;
            if (_displayMode != 1) _lastFullscreen = _displayMode;
            // An exclusive swap chain needs a visible, focused player window.
            if (!overridden && _displayMode == 0) _waitingForFocus = true;
            else if (!overridden) ApplyDisplay();
        }

        private static Vector2Int DisplaySize(int mode, int width, int height, Vector2Int window)
        {
            if (mode != 1) return new Vector2Int(width, height);
            if (window.x > 0 && window.y > 0 && window.x < width && window.y < height) return window;
            int units = Mathf.Clamp(Mathf.FloorToInt(.84f * Mathf.Min(width / 16f, height / 9f)), 1, 100);
            return new Vector2Int(units * 16, units * 9);
        }

        private void ApplyDisplay()
        {
            if (!_displayReady) return;
            var monitor = Screen.mainWindowDisplayInfo;
            int width = monitor.width > 0 ? monitor.width : Screen.currentResolution.width;
            int height = monitor.height > 0 ? monitor.height : Screen.currentResolution.height;
            if (_displayMode == 1 && monitor.workArea.width > 0 && monitor.workArea.height > 0)
            {
                width = monitor.workArea.width;
                height = monitor.workArea.height;
            }
            var size = DisplaySize(_displayMode, width, height, _windowSize);
            _waitingForFocus = false;
            _switching = true;
            _reportedMode = -1;
            Screen.SetResolution(size.x, size.y, DisplayModes[_displayMode]);
            _settleDisplay = Time.realtimeSinceStartup + .8f;
        }

        private void ChooseDisplay(int mode)
        {
            if (!_desktop || mode == _displayMode || mode < 0 || mode >= DisplayModes.Length) return;
            if (_displayReady && Screen.fullScreenMode == FullScreenMode.Windowed)
                _windowSize = new Vector2Int(Screen.width, Screen.height);
            _displayMode = mode;
            if (mode != 1) _lastFullscreen = mode;
            _protectUntil = Time.unscaledTime + .18f;
            ApplyDisplay();
            _saveDisplay = _displayReady;
            if (_settings) Redraw();
        }

        private void UpdateDisplay()
        {
            if (!_desktop) return;
            if (Keyboard.current?.f11Key.wasPressedThisFrame == true && Time.unscaledTime >= _protectUntil)
                ChooseDisplay(_displayMode == 1 ? _lastFullscreen : 1);
            if (!_displayReady) return;
            bool focused = UnityEngine.Application.isFocused;
            _focusedFrames = focused ? Mathf.Min(3,_focusedFrames+1) : 0;
            if (_waitingForFocus)
            {
                if (_focusedFrames >= 2) ApplyDisplay();
                return;
            }
            if (Time.realtimeSinceStartup < _settleDisplay || Time.frameCount < 3) return;
            int actual = DisplayIndex(Screen.fullScreenMode);
            if (_reportedMode != actual)
            {
                _reportedMode = actual;
                Debug.Log($"[SiegeDisplay] {Screen.fullScreenMode} {Screen.width}x{Screen.height} UI {_uiScale:F2} focus={focused}");
            }
            if (_focusedFrames < 3) return;
            bool requested = _switching;
            _switching = false;
            if (_saveDisplay && actual == _displayMode)
            {
                PlayerPrefs.SetInt(DisplayKey, actual);
                PlayerPrefs.Save();
            }
            _saveDisplay = false;
            if (actual == _displayMode) return;
            if (requested) Debug.LogWarning($"[SiegeDisplay] Requested {DisplayModes[_displayMode]}, active {Screen.fullScreenMode}.");
            // Reflect OS shortcuts and driver fallback, without sending a second switch request.
            _displayMode = actual;
            if (actual != 1) _lastFullscreen = actual;
            if (_settings) Redraw();
        }

        private void OnApplicationQuit()
        {
            FlushProgress();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            ReleaseUnusedSpriteBuffer();
#endif
            if (_displayReady && _saveDisplay && !_waitingForFocus &&
                Time.realtimeSinceStartup >= _settleDisplay && DisplayIndex(Screen.fullScreenMode) == _displayMode)
                PlayerPrefs.SetInt(DisplayKey, _displayMode);
        }

        private bool _confirmQuit;

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            UnityEngine.Application.Quit();
#endif
        }

        private void HandleBack()
        {
            if (DraggingArmy || PreviewingTactic || _selectedAllies.Count>0) CloseFormation();
            else if (_settings) CloseSettings();
            else if (_guide) { _guide=false; Redraw(); }
            else if (_run==null || _run.CanMobileRevive || _run.Phase is "won" or "lost") AskToQuit();
            else if (!_run.AwaitingSummon || !CancelSpecialSelection()) OpenSettings();
        }

        private void AskToQuit()
        {
            FlushProgress();
            FlushProfile();
            _confirmQuit=true;
            Redraw();
        }
        private void CancelQuit() { _confirmQuit=false; Redraw(); }

        private const string ArchiveInk="#1E162B", ArchiveBrass="#997249", ArchiveLeaf="#D7AE6C";

        // Short, stepped ends leave the central space free for a title or a page number.
        private void ArchiveTitle(RectTransform p,float x,float y,float width,float gap)
        {
            float length=(width-gap)*.5f;
            for (int side=-1;side<=1;side+=2)
            {
                float end=x+side*gap*.5f;
                Pic(p,null,end+side*length*.5f,y,length,2,ArchiveBrass);
                Pic(p,null,end+side*16,y,28,4,ArchiveLeaf);
                Pic(p,null,end,y,9,9,ArchiveLeaf).localRotation=Quaternion.Euler(0,0,45);
            }
        }

        private void ArchiveRule(RectTransform p,float x,float y,float width)
        {
            Pic(p,null,x,y,width,2,ArchiveBrass);
            for (int side=-1;side<=1;side+=2)
                Pic(p,null,x+side*width*.5f,y,8,8,ArchiveLeaf).localRotation=Quaternion.Euler(0,0,45);
        }

        private void QuitPrompt()
        {
            Shade();
            var prompt=Pic(_modal,"Panel",800,450,646,332);
            prompt.name="QuitPrompt";
            Dialog(prompt,1);
            ArchiveTitle(prompt,323,73,472,208);
            Label(prompt,"게임 종료",323,73,554,68,36,Gold,true);
            Label(prompt,Practice ? "연습 전투는 저장되지 않아요." :
                _progressFailed || _historyFailed || _saveFailed ? "저장에 실패했어요. 그래도 종료할까요?" :
                CanSuspend ? "다음에 이 판을 이어 할 수 있어요." : "게임을 종료할까요?",323,150,570,60,26,White);
            ButtonAt(prompt,"취소",192,244,238,88,CancelQuit,true,Gold,26);
            ButtonAt(prompt,"종료",454,244,238,88,QuitGame,true,"#FFA49C",26);
        }

        private void DesktopSettings()
        {
            var box = Pic(_modal,"Panel",800,450,984,CanSuspend ? 654 : 558);
            box.name = "DesktopSettings";
            Dialog(box, .96f);
            ArchiveTitle(box,492,64,832,144);
            Label(box,"설정",492,64,640,62,36,Gold,true);
            Label(box,"화면 모드",145,135,188,44,24,White);
            _resolution = Label(box,"",793,135,274,45,22,"#E7D8F2");
            for (int i=0;i<ModeNames.Length;i++)
            {
                int index=i;
                bool selected=index==_displayMode;
                var b=ButtonAt(box,ModeNames[i],206+286*i,205,268,78,()=>ChooseDisplay(index),true,
                    selected ? Gold : White,24);
                if (selected)
                {
                    var line=Pic(b,null,134,65,190,3,ArchiveLeaf);
                    line.name="SelectedMode";
                    Pic(b,null,134,65,9,9,Gold).localRotation=Quaternion.Euler(0,0,45);
                }
            }
            Label(box,"F11    창 모드 전환",492,277,568,44,22,"#DBCCE7");
            ArchiveRule(box,492,313,832);
            ButtonAt(box,_music ? "음악 켬" : "음악 끔",206,373,268,80,ToggleMusic,true,White,25);
            ButtonAt(box,_sound ? "효과음 켬" : "효과음 끔",492,373,268,80,ToggleSound,true,White,25);
            ButtonAt(box,Practice ? "연습 진행 중" : _coach ? "첫 안내 켬" : "첫 안내 끔",778,373,268,80,ToggleCoach,!Practice,White,25);
            bool live=_run?.Phase=="battle";
            if (live) ButtonAt(box,_paused ? "계속" : "정지",206,470,268,80,TogglePause,true,Gold,25);
            if (_run!=null)
                ButtonAt(box,"게임 종료",live ? 492 : 278,470,live ? 268 : 410,80,AskToQuit,true,"#FFB3AA",25);
            ButtonAt(box,"닫기",_run==null ? 492 : live ? 778 : 706,470,
                _run==null ? 300 : live ? 268 : 410,80,CloseSettings,true,White,25);
            if (CanSuspend) SaveButton(box,492,566,554,83);
        }

        private void CloseSettings() { _settings=false; Redraw(); }
        private void TogglePause() { _settings=false; _paused=!_paused; Redraw(); }
        private void ToggleCoach() { _coach=!_coach; RememberLesson(!_coach); Redraw(); }

        private void PositionServiceTip()
        {
            _tipBox.localScale=Vector3.one*(HandScale*_uiScale);
            _tip.anchoredPosition=_desktop ? new Vector2(33*_uiScale,222*_uiScale-450) :
                new Vector2(-164*HandScale,246*HandScale-450);
        }

        // Cover only the art of the inspected card. Keep its name, price and both tags exposed.
        private void PositionOfferTip()
        {
            float scale=_dialogScale*_uiScale;
            float x=(_inspecting.TryGetComponent<SiegeButton>(out var button) && button.ActionArea
                ? (RectTransform)_inspecting : (RectTransform)_inspecting.parent).anchoredPosition.x;
            _tipBox.localScale=Vector3.one*scale;
            if (_run.IsMarket)
            {
                _tipBox.localScale*=.83f;
                x=Mathf.Clamp(x,-591,591);
            }
            _tip.anchoredPosition=new Vector2(x,211)*scale;
        }

        private void Dialog(RectTransform panel, float normal)
        {
            _dialog=panel;
            _dialogScale=normal;
            panel.localScale=Vector3.one*(normal*_uiScale);
        }

        private static float DesktopScale(float fit)
        {
            if (fit <= 1.2f) return Mathf.Lerp(1f,.88f,Mathf.InverseLerp(.8f,1.2f,fit));
            if (fit <= 1.6f) return Mathf.Lerp(.88f,.83f,Mathf.InverseLerp(1.2f,1.6f,fit));
            return Mathf.Lerp(.83f,.80f,Mathf.InverseLerp(1.6f,2.4f,fit));
        }

        // Anchor each group once. Widen the logical bar when scaling down to keep the corners pinned.
        private static void PinHud(RectTransform row)
        {
            foreach (RectTransform child in row)
            {
                if (Mathf.Abs(child.anchoredPosition.x)<300) continue;
                float shift=child.anchoredPosition.x<0 ? -.5f : .5f;
                child.anchorMin=child.anchorMax=new Vector2(.5f+shift,.5f);
                child.anchoredPosition-=Vector2.right*(1600*shift);
            }
        }

        private void FitViewport(Rect safe, Vector2 screenSize)
        {
            if (safe.width < 1 || safe.height < 1) return;
            float fit=Mathf.Min(safe.width/1600, safe.height/900);
            _root.anchoredPosition=safe.center-screenSize*.5f;
            _root.localScale=Vector3.one*fit;
            _sideRoom=Mathf.Clamp(safe.width/(fit*2)-800,0,240);
            _uiScale=_desktop ? DesktopScale(fit) : 1;
            MeasureLandscape(screenSize,safe,fit);
            LayoutControls(screenSize);
        }

        private void LayoutControls(Vector2 screenSize)
        {
            LayoutLandscape();
            if (!_desktop) LayoutTouchTray();
            float k=_uiScale;
            if (_synergyRail) _synergyRail.anchoredPosition=new Vector2(-696-_sideRoom,90);
            if (_invaderRail) _invaderRail.anchoredPosition=new Vector2(749+_sideRoom,83);
            if (_desktop && _tray)
            {
                _tray.localScale=Vector3.one*k;
                _tray.anchoredPosition=Vector2.up*(450*(k-1));
                if (_table && _table.parent==_tray) AlignDeal();
            }
            if (_actions)
            {
                _actions.localScale=Vector3.one*k;
                _actions.anchoredPosition=new Vector2(800*(1-k)+_sideRoom,450*(k-1));
            }
            if (_topBar && _strip)
            {
                _topBar.localScale=_strip.localScale=Vector3.one*k;
                _topBar.sizeDelta=new Vector2((1600+_sideRoom*2)/k,2*BeltY);
                _strip.sizeDelta=new Vector2((1600+_sideRoom*2)/k,54);
                _topBar.anchoredPosition=new Vector2(0,450-BeltY*k);
                _strip.anchoredPosition=new Vector2(0,450-83*k);
            }
            if (_tip && _tip.gameObject.activeSelf) FitDealCaptions(true);
            if (!_desktop) return;
            if (_focus>=0 && _tipBox && _tip.gameObject.activeSelf && _run?.Phase=="prepare")
                PositionServiceTip();
            if (_dialog) _dialog.localScale=Vector3.one*(_dialogScale*k);
            if (_tipKind==TipKind.OfferSet && _inspecting && _tip.gameObject.activeSelf) PositionOfferTip();
            if (_resolution) _resolution.text=$"{(int)screenSize.x} × {(int)screenSize.y}";

        }
    }
}
