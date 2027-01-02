using System;
using System.Collections.Generic;
using System.Linq;
using PokerDungeon.Application.Siege;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static PokerDungeon.Presentation.Siege.SiegeLabels;

namespace PokerDungeon.Presentation.Siege
{
    public sealed partial class SiegeScreen : MonoBehaviour
    {
        private const string Gold = "#FFDB89", White = "#FFF4E1", Lilac = "#D0B7FC";
        private readonly Dictionary<string, Sprite> _sprites = new();
        private RectTransform _root, _field, _controls, _modal, _tip, _tipBox, _effects;
        private TMP_FontAsset _font;
        private SiegeRun _run;
        private Domain.Siege.SiegeBalance _data;
        private string _json;
        private int _speed = 1, _focus = -1;
        private bool _guide, _paused, _settings, _desktop;
        private SiegeButton _primary;
        private TextMeshProUGUI _mana, _hint;
        private Rect _safe;
        private Func<string> _getTip;
        private float _clock;
        private float _touchUntil, _readySince, _lastSpend = -1, _protectUntil;
        private RectTransform _inspecting;
        private Image _tipSurface;
        private Vector2 _touchPoint;
        private int _iconCount;

        private static void TrackBackKey(InputDevice device, InputDeviceChange change)
        {
            // Start edge tracking before Android can deliver both Back events in the same frame.
            if (device is Keyboard keyboard &&
                change is InputDeviceChange.Added or InputDeviceChange.Reconnected or InputDeviceChange.Enabled)
                _ = keyboard.escapeKey.wasPressedThisFrame;
        }

        private void Awake()
        {
            InputSystem.onDeviceChange += TrackBackKey;
            foreach (var device in InputSystem.devices) TrackBackKey(device, InputDeviceChange.Added);
            _desktop = !UnityEngine.Application.isMobilePlatform;
            StartDiagnostics();
            StartDisplay();
            _json = Resources.Load<TextAsset>("SiegeBalance").text;
            _data = Domain.Siege.SiegeBalance.Parse(_json);
            _font = TMP_FontAsset.CreateFontAsset(Resources.Load<Font>("Galmuri11"), 48, 5,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048);
            // Restore a little stroke weight lost when pixel lettering is scaled down.
            _font.material.SetFloat(ShaderUtilities.ID_FaceDilate,.07f);
            var canvas = new GameObject("SiegeCanvas", typeof(Canvas), typeof(SiegeFormationRaycaster));
            canvas.GetComponent<SiegeFormationRaycaster>().Screen=this;
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            if (!EventSystem.current)
            {
                var events = new GameObject("SiegeInput",typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
            var sides = Pic((RectTransform)canvas.transform,"Title",0,0,0,0,"#59405F");
            sides.anchorMin=Vector2.zero;
            sides.anchorMax=Vector2.one;
            sides.offsetMin=sides.offsetMax=Vector2.zero;
            _root = Node((RectTransform)canvas.transform, "SafeArea", 800, 450, 1600, 900);
            Fit();
            _ground=Pic(_root,null,800,450,1600,900,"#191328");
            _court=Pic(_root,"BattleCourt",800,460,1600,700).GetComponent<Image>();
            _court.gameObject.AddComponent<SiegePanorama>();
            // Extend the night sky without stretching the towers or repeating the same stars.
            var sky=Pic(_root,null,800,55,1600,110,"#DDD1F5").GetComponent<Image>();
            _sky=sky.rectTransform;
            var background=_court.sprite.texture;
            sky.sprite=_sprites["NightSky"]=Sprite.Create(background,new Rect(0,background.height-3,background.width,3),
                Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            _night=Pic(_root,null,800,55,1600,110,"#110E21B8");
            for (int i=0;i<30;i++)
            {
                var star=Pic(_night,null,800,55,i%3==0 ? 3 : 2,2,"#EECEFF88");
                star.anchorMin=star.anchorMax=new Vector2((24+(i*293)%1550)/1600f,(6+(i*41)%99)/110f);
                star.anchoredPosition=Vector2.zero;
            }
            // Continue the brickwork beneath the floating battle buttons without stretching the court.
            var masonry=Pic(_root,null,800,855,1600,90,"#B5A9CE").GetComponent<Image>();
            _brick=masonry.rectTransform;
            var stone=_court.sprite.texture;
            masonry.sprite=_sprites["Parapet"]=Sprite.Create(stone,new Rect(0,0,stone.width,8),
                Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            masonry.type=Image.Type.Tiled;
            masonry.pixelsPerUnitMultiplier=.5f;
            if (UnityEngine.Application.isMobilePlatform)
            {
                Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }
            _learned=!UnityEngine.Application.isBatchMode && PlayerPrefs.GetInt(CoachKey,0)!=0;
            // The optional hints setting must never bypass the first practice battle.
            _practiceDone=!UnityEngine.Application.isBatchMode && PlayerPrefs.GetInt(PracticeKey,0)!=0;
            LoadCodex();
            LoadHistory();
            InitProgress();
            // Batch the Korean title glyphs into one atlas update before the first canvas layout.
            if (!_desktop)
            {
                double start = Time.realtimeSinceStartupAsDouble;
                _font.TryAddCharacters(HasResume
                    ? "POKER DUNGEON이어하기새게임연습전투도감적설정" + SavedDescription()
                    : "POKER DUNGEON게임시작연습전투도감적설정");
                TraceSlowOperation("title-letters", start);
            }
            SetupSound();
            _castle = Layer("Castle");
            _castle.gameObject.AddComponent<RectMask2D>();
            _summonFx = Layer("SummonFx");
            _conjureFloor = Layer("ConjureFloor");
            _danger=Layer("BossFloor").gameObject.AddComponent<SiegeDanger>();
            _danger.raycastTarget=false;
            _danger.gameObject.SetActive(false);
            _field = Layer("Field");
            _focusLayer = Layer("FormationFocus");
            _summonStage = Layer("Arrival");
            _effects = Layer("Effects");
            _controls = Layer("Controls");
            _procFx = Layer("RelicFx");
            _formationFloor=Layer("PlacementFloor");
            _formationFloor.gameObject.SetActive(false);
            _modal = Layer("Overlay");
            _tip = Layer("Hint");
            _tipBox = Pic(_tip,"Panel",800,450,526,214);
            _tipSurface=_tipBox.GetComponent<Image>();
            _tipBox.gameObject.AddComponent<SiegePointer>().Tap=_=>HideTip();
            _hint = Label(_tipBox, "",263,107,462,170,25);
            _hint.lineSpacing = 24;
            _tip.gameObject.SetActive(false);
            _coach=!_learned;
            Redraw();
        }

        private void SetCourtVisible(bool visible)
        {
            // The title is opaque, including the menus drawn over it. Keep the cached
            // artwork, but skip geometry and overdraw for the bridge, sky and 30 stars.
            if (_court.gameObject.activeSelf == visible) return;
            _court.gameObject.SetActive(visible);
            _sky.gameObject.SetActive(visible);
            _night.gameObject.SetActive(visible);
            _brick.gameObject.SetActive(visible);
        }

        private void Fit()
        {
            if (_safe != Screen.safeArea && (DraggingArmy || PreviewingTactic)) CloseFormation();
            _safe = Screen.safeArea;
            FitViewport(_safe, new Vector2(Screen.width,Screen.height));
        }

        private void OnDestroy()
        {
            ReleaseShare();
            InputSystem.onDeviceChange -= TrackBackKey;
            FlushProgress();
            StopDiagnostics();
            ReleaseDamageInk();
            if (_riskRim) Destroy(_riskRim);
            FlushProfile();
            if (_sprites.TryGetValue("FocusRing",out var ring)) Destroy(ring.texture);
            if (_sprites.TryGetValue("Fx/Eclipse",out var moon)) Destroy(moon.texture);
            foreach (var sprite in _sprites.Values) Destroy(sprite);
            if (_shadow) { Destroy(_shadow.texture); Destroy(_shadow); }
            DetachRun();
            if (_glow) { Destroy(_glow.texture); Destroy(_glow); }
            if (_font && _font != TMP_Settings.defaultFontAsset) Destroy(_font);
        }

        private RectTransform Layer(string label) => Node(_root,label,800,450,1600,900);

        private static readonly Type[] RectComponents = { typeof(RectTransform) };

        private static RectTransform Node(RectTransform parent,string label,float x,float y,float w,float h)
        {
            var rect = (RectTransform)new GameObject(label,RectComponents).transform;
            rect.SetParent(parent,false);
            rect.sizeDelta = new Vector2(w,h);
            var bounds = parent.sizeDelta;
            rect.anchoredPosition = new Vector2(x - bounds.x/2, bounds.y/2 - y);
            return rect;
        }

        private static Color Ink(string hex) => ColorUtility.TryParseHtmlString(hex,out var c) ? c : Color.white;

        private Sprite Art(string key,int frame = -1)
        {
            if (frame>=0 && key.StartsWith("Units/",StringComparison.Ordinal)) return Strip(key)[frame];
            string id = frame < 0 ? key : key + frame;
            if (_sprites.TryGetValue(id,out var result)) return result;
            var tex = Resources.Load<Texture2D>("SiegeArt/" + key);
            if (!tex) throw new InvalidOperationException(key);
            tex.filterMode = FilterMode.Point;
            int w = frame < 0 ? tex.width : tex.width / 4;
            var border = key == "Panel" || key == "Button" ? Vector4.one * 12 : Vector4.zero;
            result = Sprite.Create(tex,new Rect(Math.Max(0,frame)*w,0,w,tex.height),Vector2.one/2,
                100,0,SpriteMeshType.FullRect,border);
            _sprites.Add(id,result);
            return result;
        }

        private RectTransform Pic(RectTransform parent,string key,float x,float y,float w,float h,
            string tint = "#FFFFFF", int frame = -1)
        {
            var rect = Node(parent,key ?? "Shade",x,y,w,h);
            var img = rect.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (key != null) img.sprite = Art(key,frame);
            img.color = Ink(tint);
            if (key == "Panel" || key == "Button")
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = .45f;
            }
            return rect;
        }

        private TextMeshProUGUI Label(RectTransform parent,string value,float x,float y,float w,float h,
            int size, string hex = White, bool bold = false)
        {
            var label = Node(parent,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            label.text = value;
            label.raycastTarget = false;
            label.fontSize = label.fontSizeMax = size;
            // Reserve room for Korean glyphs. Avoid fitting a long sentence by halving its type.
            label.fontSizeMin = size * .90f;
            label.characterSpacing = size < 48 ? 3.0f : 1f;
            label.lineSpacing = 30;
            label.enableAutoSizing = true;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Ink(hex);
            if (bold && size >= 32) label.fontStyle = FontStyles.Bold;
            return label;
        }

        private static void Clear(RectTransform layer)
        {
            for (int i = layer.childCount-1; i>=0; --i)
            {
                var child = layer.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private void Click(RectTransform rect,string name,Action action,bool enabled = true)
        {
            rect.name = name;
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<SiegeButton>();
            button.EarliestPress = _protectUntil;
            if(name is "전투 시작" or "넘기기") button.EarliestPress=Mathf.Max(_protectUntil,_readySince+.2f);
            button.targetGraphic = image;
            button.interactable = enabled;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f,1.22f,1.25f);
            colors.pressedColor = new Color(.7f,.68f,.75f);
            colors.disabledColor = new Color(.5f,.5f,.6f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => {
                if (!button || !button.isActiveAndEnabled || !button.IsInteractable() || DraggingArmy) return;
                if (_lessonExit || _turnSlot>=0 || _saleConfirm && !rect.IsChildOf(_saleConfirm)) return;
                if (_contributionPanel && !rect.IsChildOf(_contributionPanel)) return;
                if ((_guide || _settings) && !rect.IsChildOf(_modal)) return;
                if (_run?.Phase is "offer" or "revive" && !rect.IsChildOf(_modal)) return;
                if (_run?.IsMarket == true) TraceState("tap "+name);
                if (button.InspectOnHold) _lastSpend=Time.unscaledTime;
                UiSound(name);
                if (name=="닫기" || name=="게임 시작" || name=="전투 시작" || name=="다시 도전" || name.StartsWith("Relic") || name=="지나가기")
                    _protectUntil=Time.unscaledTime+.18f;
                action();
                TraceCompletedAction(name);
            });
        }

        private RectTransform ButtonAt(RectTransform p,string text,float x,float y,float w,float h,Action onClick,
            bool enabled = true,string color = Gold,int size = 28)
        {
            var b = Pic(p,"Button",x,y,w,h);
            Click(b,text.Split('\n')[0],onClick,enabled);
            if (enabled && (text is "전투 시작" or "넘기기" or "게임 시작" or "이어하기" or "다시 도전" or "실전으로" or "한 번에 공개" or "결과 보기"))
            {
                bool violet=text is "넘기기" or "한 번에 공개";
                SiegeInlay.ActionFace(b,Ink(violet ? "#7341AB" : "#FFB355"),
                    Ink(violet ? "#B180E5" : "#FFE393"),Ink(violet ? "#55258F" : "#DA7332"));
                color=violet ? White : "#401C23";
            }
            Label(b,text,w/2,h/2,w-46,h-32,Math.Max(23,size),enabled ? color : "#BBADCA",true);
            return b;
        }

        private RectTransform CardAction(RectTransform owner,float x,float y,float w,float h,bool enabled)
        {
            var button=owner.GetComponent<SiegeButton>();
            var face=Pic(owner,"Button",x,y,w,h,enabled ? "#FFFFFF" : "#9E89AE");
            face.name="CardAction";
            button.ActionArea=face;
            button.targetGraphic=face.GetComponent<Image>();
            if (enabled)
            {
                SiegeInlay.ActionFace(face,Ink("#FFB355"),Ink("#FFE393"),Ink("#DA7332"));
                button.targetGraphic=face.GetComponentInChildren<SiegeInlay>(true);
            }
            return face;
        }

        private enum TipKind { Normal, Unit, Wave, OfferSet, MarketPotion, BattlePotion }
        private TipKind _tipKind;
        private RectTransform _waveLine;

        private void Tip(RectTransform target, Func<string> value, int focus = -1, TipKind kind = TipKind.Normal, RectTransform underline = null)
        {
            target.GetComponent<Image>().raycastTarget = true;
            var pointer = target.gameObject.AddComponent<SiegePointer>();
            if (target.TryGetComponent<SiegeButton>(out var action))
            {
                action.InspectOnHold = focus>=0;
                action.EarliestPress=Mathf.Max(action.EarliestPress,_lastSpend+.18f);
            }
            void Inspect()
            {
                if (_waveLine) _waveLine.gameObject.SetActive(false);
                ClearRelicLinks();
                _inspecting=target;
                _getTip=value;
                _tipKind=kind;
                _waveLine=underline;
                if (_waveLine) _waveLine.gameObject.SetActive(true);
                SetFocus(focus);
            }
            pointer.Enter = (pos,pressed) => {
                if (DraggingArmy || PreviewingTactic || (ShowingHand && focus<0)) return false;
                if (action && action.ActionArea && (action.InAction(pos) || kind==TipKind.OfferSet))
                    return true;
                // The reveal button can turn into the heal tile under a stationary pointer.
                // Wait for deliberate movement or a press before taking focus.
                if (!pressed && (ShowingHand || (_holdFocus && (pos-_revealPoint).sqrMagnitude<64))) return false;
                _holdFocus=false;
                if (focus>=0) EndSummon();
                _touchUntil=0;
                Inspect();
                return true;
            };
            pointer.Exit = next => {
                if (_getTip!=value || Time.unscaledTime<_touchUntil) return;
                // Moving from the preview to the cost stays inside the same service tile.
                if (focus>=0 && next && target.parent==next.transform && next.TryGetComponent<SiegeButton>(out _))
                {
                    _inspecting=target.parent as RectTransform;
                    return;
                }
                HideTip();
            };
            pointer.Tap = pos => {
                if (!target || !target.gameObject.activeInHierarchy || ShowingHand || DraggingArmy) return;
                if (action && action.InAction(pos)) return;
                if (!action && target.GetComponent<Button>() != null) return;
                Inspect();
                _touchPoint=pos;
                _touchUntil=Time.unscaledTime+2.2f;
                ShowTip(pos);
            };
        }

        private void HideTip()
        {
            ClearBattleUnitTip();
            ClearRelicLinks();
            FitDealCaptions(false);
            _touchUntil = 0;
            _getTip = null;
            _inspecting=null;
            if (_waveLine) _waveLine.gameObject.SetActive(false);
            _waveLine=null;
            SetFocus(-1);
            _tip.gameObject.SetActive(false);
        }

        private void HandleDesktopKeys(Keyboard keyboard)
        {
            if (!_desktop || keyboard == null || _settings || DraggingArmy || ShowingAdventure) return;
            if (_run.Phase is "battle" or "prepare")
            {
                // A blocked or empty slot must not discard a different key in the same frame.
                if (keyboard.qKey.wasPressedThisFrame) PressBottle(0);
                if (keyboard.wKey.wasPressedThisFrame) PressBottle(1);
                if (keyboard.eKey.wasPressedThisFrame) PressBottle(2);
                if (_run.Phase=="battle") return;
            }
            if (Time.unscaledTime < _protectUntil || _run.Phase is not ("draw" or "prepare")) return;
            if (keyboard.tabKey.wasPressedThisFrame)
            {
                _guide = !_guide;
                _protectUntil = Time.unscaledTime + .18f;
                Redraw();
            }
            else if (!_guide && keyboard.spaceKey.wasPressedThisFrame)
            {
                if (_run.AwaitingSummon)
                {
                    ConfirmSpecialSummon();
                    return;
                }
                // The result owns this key press even during the battle button's input guard.
                if (_run.Phase=="prepare" && _announcement && _announcement.gameObject.activeSelf)
                {
                    DismissResult();
                    return;
                }
                if (_primary && _primary.isActiveAndEnabled && Time.unscaledTime>=_primary.EarliestPress)
                    _primary.onClick.Invoke();
            }
        }

        private void Update()
        {
            if (_resumeTracePending) TraceResumeCost();
            if (_progressWrite!=null && _progressWrite.IsCompleted) FinishProgressWrite();
            if (_profileWrite!=null && _profileWrite.IsCompleted) FinishProfileWrite();
            if (_historyWrite!=null && _historyWrite.IsCompleted)
            {
                FinishHistoryWrite();
                if (_historyFailed && !_screenRecovery && _run?.Phase is "lost" or "won") Redraw();
            }
            if (_screenRecovery)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Redraw();
                return;
            }
            CheckProgress();
            if (_screenRecovery) return;
            if (Screen.safeArea != _safe) Fit();
            if (PreviewingTactic && !CanPlace) EndTacticPreview();
            AdvanceTacticArt();
            if (AdvanceVictoryParade()) return;
            if (_contributionPanel)
            {
                HandleContributionKeys(Keyboard.current);
                return;
            }
            if (_diagnosticPage)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame==true) CloseDiagnostics();
                return;
            }
            if (_saleConfirm)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame==true) CancelSale();
                return;
            }
            UpdateDisplay();
            if (_turnSlot>=0) { AdvanceLastCard(); return; }
            if (_replacePrompt)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CancelReplacement();
                return;
            }
            if (_historyOpen || _difficultyOpen)
            {
                if (_difficultyOpen) AnimateDifficulty();
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseArchive();
                else if (_difficultyOpen && _desktop && Keyboard.current!=null && Time.unscaledTime>=_protectUntil)
                {
                    if (Keyboard.current.leftArrowKey.wasPressedThisFrame) TurnDifficulty(-1);
                    else if (Keyboard.current.rightArrowKey.wasPressedThisFrame) TurnDifficulty(1);
                }
                else if (_report!=null) RefreshTip();
                return;
            }
            if (_codexOpen)
            {
                AnimateCodex();
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseCodex();
                else if (_desktop && Keyboard.current != null && Time.unscaledTime>=_protectUntil)
                {
                    if (Keyboard.current.leftArrowKey.wasPressedThisFrame) TurnPage(-1);
                    if (Keyboard.current.rightArrowKey.wasPressedThisFrame) TurnPage(1);
                }
                return;
            }
            bool back=Keyboard.current?.escapeKey.wasPressedThisFrame==true;
            if (_shareRecord != null) { if (back) CloseShare(); return; }
            if (_confirmQuit)
            {
                if (back) CancelQuit();
                return;
            }
            if (_run == null || _run.CanMobileRevive)
            {
                if (back) HandleBack();
                return;
            }
            if (_unlockRun==_run && _unlockSettled && _unlockPage<_unlockIds.Count && !_settings && !_guide)
            {
                var keys=Keyboard.current;
                if (keys!=null && (keys.escapeKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame ||
                    keys.spaceKey.wasPressedThisFrame)) AdvanceUnlock();
                return;
            }
            if (back)
            {
                HandleBack();
                return;
            }
            if (Practice && AdvanceLesson()) return;
            HandleDesktopKeys(Keyboard.current);
            if (_run.Phase == "battle" && !_guide && !_settings && !_paused)
            {
                float step = Time.unscaledDeltaTime * _speed;
                if (Practice && !_practiceDrank) step=Mathf.Min(step,Mathf.Max(0,1.15f-_clock));
                _clock += step;
                if (step>0) _run.Tick(step);
                TrackBattle();
                if (_run.Phase!="battle") TraceState("battle-ended");
                CaptureCombatProgress();
                RefreshPotion();
                if (_run.Phase != "battle")
                {
                    if (_run.CanMobileRevive)
                    {
                        ClearEffects();
                        _protectUntil=Time.unscaledTime+.32f;
                        SaveProgress();
                        Redraw();
                        return;
                    }
                    if (!Practice && _coach && _run.Phase=="lost") { _coach=false; RememberLesson(true); }
                    EndHonors();
                    ClearEffects();
                    if (_run.Phase=="prepare" && _run.PhoenixUsed) ReturnWithFeather();
                    ResetBattleCursor();
                    SaveProgress();
                    Redraw();
                    ShowRoundHonors();
                    if (BeginVictoryParade()) return;
                }
                else if (_run.Relics.Count != _iconCount) Redraw();
                else Stats();
            }
            if (_screenRecovery) return;
            if (_openingAsset<Suits.Length+2 && _run.Wave==1 && _run.Phase is "offer" or "draw")
                WarmFirstHand();
            if (ShowingAdventure) { RefreshTip(); return; }
            if (_run.Phase=="draw" && !_guide && !_settings)
            {
                AnimateDeal();
                WarmService();
            }
            if (_run.Phase=="prepare" && _income && _income.enabled && !ShowingInterest)
                _income.enabled=false;
            Animate();
            UpdateBossSign();
            AdvanceEffects();
            RefreshCoach();
            RefreshTip();
        }

        private void RefreshTip()
        {
            if (_getTip != null && (!_inspecting || !_inspecting.gameObject.activeInHierarchy ||
                _touchUntil>0 && Time.unscaledTime>=_touchUntil)) HideTip();
            if (_getTip == null) return;
            if (_touchUntil>0) ShowTip(_touchPoint);
            else if (Pointer.current != null) ShowTip(Pointer.current.position.ReadValue());
        }

        private void ShowTip(Vector2 position)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root,position,null,out var p);
            if (TryBattleUnitTip(p)) return;
            string text = _getTip();
            if (_hint.text!=text) _hint.text=text;
            bool service=_focus>=0 && _run?.Phase=="prepare";
            int rows=1;
            for(int i=0;i<text.Length;i++) if(text[i]=='\n') rows++;
            bool offer=_tipKind==TipKind.OfferSet;
            bool compact=_tipKind is TipKind.Unit or TipKind.Wave;
            // A pinned hint consumes a tap on its panel. Hover hints must stay transparent to the mouse.
            _tipSurface.raycastTarget=_touchUntil>0;
            float width=service ? 1248 : offer ? 472 : _tipKind==TipKind.MarketPotion ? 396 : _tipKind switch { TipKind.Unit=>rows>3 ? 424 : 358, TipKind.Wave=>430, _=>526 };
            float height=service ? 96 : offer ? 32+rows*33 : compact ? 38+rows*33 : 58+rows*39;
            _tipBox.sizeDelta=new Vector2(width,height);
            _hint.rectTransform.sizeDelta=new Vector2(width-(offer ? 36 : compact ? 44 : 64),height-(service ? 18 : offer ? 24 : compact ? 30 : 42));
            float size=compact ? (_desktop ? 22 : 24) : 25;
            _hint.fontSizeMax=size;
            _hint.fontSizeMin=size*.9f;
            _hint.lineSpacing=service ? 15 : compact || offer ? 10 : 24;
            if (_tipKind==TipKind.MarketPotion)
            {
                float scale=_dialogScale*_uiScale;
                _tipBox.localScale=Vector3.one*(scale*.95f);
                _tip.anchoredPosition=new Vector2(-592,102)*scale;
            }
            else if (_tipKind==TipKind.BattlePotion)
            {
                bool warning=_bossSign && _bossSign.gameObject.activeSelf;
                float scale=(warning ? .77f : .91f)*_uiScale;
                _tipBox.localScale=Vector3.one*scale;
                _tip.anchoredPosition=new Vector2(-800-_sideRoom+BeltX*_uiScale,
                    450-143*_uiScale-height*.5f*scale);
            }
            else if (offer) PositionOfferTip();
            else if (service) PositionServiceTip();
            else
            {
                float scale=.91f*_uiScale;
                _tipBox.localScale=Vector3.one*scale;
                float half=height*.5f*scale;
                float xLimit=785-width*.5f*scale;
                float gap=_tipKind==TipKind.Unit ? 26 : 37;
                float y=p.y>0 ? p.y-half-gap : p.y+half+gap;
                _tip.anchoredPosition=new Vector2(Mathf.Clamp(p.x,-xLimit,xLimit),Mathf.Clamp(y,half-435,435-half));
                if (_tipKind==TipKind.Unit && _run?.Phase=="prepare") FitPreparationTip(p,width*scale,half);
            }
            _tip.gameObject.SetActive(true);
            FitDealCaptions(true);
        }
    }
}
