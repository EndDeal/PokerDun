using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Domain.Combat;
using PokerDungeon.Infrastructure.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Dungeon
{
    [RequireComponent(typeof(Canvas))]
    public sealed class DungeonCombatView : MonoBehaviour
    {
        [SerializeField] private BasicDungeonDataAsset _data;
        [SerializeField, Min(0.01f)] private float _travelSeconds = 0.55f;
        [SerializeField, Min(0f)] private float _resultSeconds = 0.45f;

        private readonly Dictionary<int, RectTransform> _tokens = new Dictionary<int, RectTransform>();
        private DungeonWave _focusedWave;
        private DungeonDefinition _definition;
        private DungeonRun _run;
        private DungeonHud _hud;
        private TMP_FontAsset _font;
        private GrowthHud _growthHud;
        private CampaignHud _campaignHud;
        private Button _prestigeButton;
        private GameObject _settingsOverlay;
        private RectTransform _settings;
        private RectTransform _restartConfirmation;
        private InputAction _escapeMenu;
        private GameObject _guide;
        private PrestigeRules _prestigeRules;
        private PrestigeProgress _profile;
        private PrestigeHud _prestigeHud;
        private long _lastPrestigeReward;
        private int _baseSlots;
        private readonly AutomationSettings _automation = new AutomationSettings();
        private RectTransform _controls;
        private TMP_Text _speedText;
        private TMP_Text _soundText;
        private bool _sound = true;
        private DungeonArt _art;
        private DungeonSound _audio;

        private void Start()
        {
            try
            {
                if (_data == null)
                {
                    throw new InvalidOperationException("던전 전투 데이터가 연결되지 않았습니다.");
                }
                _prestigeRules = _data.LoadPrestigeRules();
                var save = UnityEngine.Application.isBatchMode ? null : GameSaveStore.Read(GameSaveStore.DefaultPath);
                _profile = save?.ReadProfile() ?? PrestigeStore.Load();
                LoadOptions(save?.Options);
                _font = LoadKoreanFont();
                _art = new DungeonArt();
                if (!UnityEngine.Application.isBatchMode) _audio = new DungeonSound(gameObject);
                if (!TryGetComponent<GraphicRaycaster>(out _))
                {
                    gameObject.AddComponent<GraphicRaycaster>();
                }
                if (EventSystem.current == null)
                {
                    new GameObject("Dungeon Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                }
                _controls = DungeonHud.Rect((RectTransform)transform, "Dungeon Controls", 0, 0, 1920, 1080);
                GrowthHud.CreateButton(_controls, _font, "Settings", "설정", 850, 459, 100, 44,
                    ToggleSettings, true, out _);
                GrowthHud.CreateButton(_controls, _font, "Codex", "도감", 733, 459, 100, 44,
                    () => OpenGuide(true), true, out _);
                GrowthHud.CreateButton(_controls, _font, "Battle Speed", $"{_automation.Speed}×", 616, 459, 100, 44,
                    ChangeSpeed, true, out _speedText);
                CreateSettingsMenu();
                _prestigeButton = GrowthHud.CreateButton(_controls, _font, "Prestige", "초월 정산", 730, 350, 160, 40,
                    () => _prestigeHud.Open(_lastPrestigeReward, _run.Rules.MaxSlots - _baseSlots), true, out _);
                _prestigeHud = new PrestigeHud((RectTransform)transform, _font, _profile, _prestigeRules,
                    StartFreshRun, Persist);
                StartNewRun(save);
                _escapeMenu = new InputAction("Dungeon menu", InputActionType.Button, "<Keyboard>/escape");
                _escapeMenu.performed += OnEscape;
                _escapeMenu.Enable();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void CreateSettingsMenu()
        {
            var backdrop = DungeonHud.Block((RectTransform)transform, "Settings Overlay", 0, 0, 0, 0,
                new Color32(9, 15, 16, 208));
            backdrop.raycastTarget = true;
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            _settingsOverlay = backdrop.gameObject;
            var panelColor = new Color32(25, 44, 46, 255);
            var titleColor = new Color32(242, 192, 105, 255);
            _settings = DungeonHud.Block(backdrop.rectTransform, "Settings Panel", 0, 0, 420, 390, panelColor).rectTransform;
            DungeonHud.CreateLabel(_settings, _font, "메뉴 · 설정", 0, 152, 340, 44, 28, titleColor,
                TextAlignmentOptions.Center);
            GrowthHud.CreateButton(_settings, _font, "Sound", SoundLabel(), 0, 92, 320, 44, ToggleSound, true, out _soundText);
            GrowthHud.CreateButton(_settings, _font, "Automation", "자동화 설정", 0, 36, 320, 44, () =>
            {
                CloseSettings();
                _growthHud.ToggleAutomation();
            }, true, out _);
            GrowthHud.CreateButton(_settings, _font, "Help", "도움말", 0, -20, 320, 44, () => OpenGuide(false), true, out _);
            GrowthHud.CreateButton(_settings, _font, "Restart Run", "새 런 시작", 0, -76, 320, 44,
                () => ShowSettings(confirmRestart: true), true, out _);
            GrowthHud.CreateButton(_settings, _font, "Resume", "계속하기 (ESC)", 0, -138, 320, 44,
                CloseSettings, true, out _, highlight: true);
            _restartConfirmation = DungeonHud.Block(backdrop.rectTransform, "Restart Confirmation", 0, 0, 640, 260,
                panelColor).rectTransform;
            DungeonHud.CreateLabel(_restartConfirmation, _font, "새 런을 시작할까요?", 0, 74, 540, 46, 28, titleColor,
                TextAlignmentOptions.Center);
            DungeonHud.CreateLabel(_restartConfirmation, _font,
                "현재 런이 초기화됩니다. 기존 초월석과 영구 강화는 유지됩니다.", 0, 12, 610, 40, 19, Color.white,
                TextAlignmentOptions.Center);
            GrowthHud.CreateButton(_restartConfirmation, _font, "Cancel Restart", "취소", -140, -72, 240, 48,
                () => ShowSettings(confirmRestart: false), true, out _, highlight: true);
            GrowthHud.CreateButton(_restartConfirmation, _font, "Confirm Restart", "새 런 시작", 140, -72, 240, 48,
                StartFreshRun, true, out _);
            CloseSettings();
        }

        private bool IsSettingsOpen => _settingsOverlay != null && _settingsOverlay.activeSelf;
        private bool IsCombatPaused => IsSettingsOpen || (_campaignHud != null && _campaignHud.PausesCombat);

        private void ToggleSettings()
        {
            if (!IsSettingsOpen) ShowSettings(confirmRestart: false);
            else if (_restartConfirmation.gameObject.activeSelf) ShowSettings(confirmRestart: false);
            else CloseSettings();
        }

        private void ShowSettings(bool confirmRestart)
        {
            _settingsOverlay.transform.SetAsLastSibling();
            _settings.gameObject.SetActive(!confirmRestart);
            _restartConfirmation.gameObject.SetActive(confirmRestart);
            _settingsOverlay.SetActive(true);
        }

        private void CloseSettings() => _settingsOverlay.SetActive(false);

        private void StartFreshRun()
        {
            CloseSettings();
            PauseAutomation();
            _automation.PromoteRoom = 0;
            _automation.ReforgeRoom = 0;
            StartNewRun();
            Persist();
        }

        private int? NewRunSeed() => UnityEngine.Application.isBatchMode ? (int?)null : Guid.NewGuid().GetHashCode();

        private void StartNewRun(GameSaveData save = null)
        {
            StopAllCoroutines();
            _focusedWave = null;
            _prestigeHud.Close();
            _growthHud?.Destroy();
            _campaignHud?.Destroy();
            _definition = _data.LoadDefinition();
            _baseSlots = _definition.SlotCount;
            _run = _data.CreateRun(_definition, _profile.GetBonuses(_prestigeRules), save?.Run == null ? NewRunSeed() : null);
            TryRestore(save);
            if (_run.CollectGrandChampionBonus(_profile, _prestigeRules) > 0) Persist();
            _growthHud = new GrowthHud((RectTransform)transform, _font, _art, _run, _definition.Cards,
                BeginFight, () => OpenCampaign(false, expandMerchant: true), RestartEmptyRun, _automation, OnManagementChanged, slot =>
                {
                    if (_run.ActiveCombat == null) _hud.ShowSlotPreview(slot);
                });
            _controls.SetAsLastSibling();
            _campaignHud = new CampaignHud((RectTransform)transform, _font, _run, _definition.Cards, () =>
            {
                _campaignHud.Close();
                if (_run.ActiveCombat == null) RefreshPlanningBoard();
                _growthHud.Open();
            }, OnCampaignChanged);
            RefreshPlanningBoard();
            _prestigeButton.gameObject.SetActive(_run.CoreHealth == 0);
            if (_run.ActiveWaves.Count > 0)
            {
                foreach (var wave in _run.ActiveWaves) _run.TryAdvanceWave(wave);
                FocusWave(_run.ActiveWaves[0]);
                StartCoroutine(Play());
            }
            if (_run.RelicChoices.Count != 0 || _run.HasMerchant) OpenCampaign(false);
            else if (_run.CoreHealth == 0) _prestigeHud.Open(_lastPrestigeReward, _run.Rules.MaxSlots - _baseSlots);
            else _growthHud.Open();
        }

        private void TryRestore(GameSaveData save)
        {
            _lastPrestigeReward = 0;
            if (save?.Run == null) return;
            try
            {
                _run.Restore(save.Run);
                _lastPrestigeReward = save.LastPrestigeReward;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is FormatException ||
                                              exception is InvalidOperationException || exception is OverflowException)
            {
                Debug.LogWarning("던전 저장 데이터를 검증할 수 없어 새 런을 시작합니다.");
                _run = _data.CreateRun(_definition, _profile.GetBonuses(_prestigeRules), NewRunSeed());
            }
        }

        private void RefreshPlanningBoard()
        {
            CreateBoard(_run.InspectLayout());
            _hud.ShowIdle(_run.CoreHealth, _run.MaxCoreHealth, _run.Gold, _run.Round, _profile.BestRound);
            _hud.ShowSlotPreview(_growthHud.SelectedSlot);
        }

        private void CreateBoard(DungeonDefinition definition)
        {
            _hud?.Destroy();
            _hud = new DungeonHud((RectTransform)transform, _font, definition, _art, _run.GetRoomAt);
            _hud.ShowProfile(_profile.Stones);
        }

        private void OnManagementChanged()
        {
            if (_run.ActiveCombat == null) RefreshPlanningBoard();
            else _hud.ShowResources(_run.CoreHealth, _run.MaxCoreHealth, _run.Gold);
            _campaignHud.RefreshMerchant();
            Persist();
        }

        private void OnCampaignChanged()
        {
            OnManagementChanged();
            _growthHud.Open();
        }

        private void RestartEmptyRun()
        {
            if (!_run.CanManage || _run.ActiveCombat != null || _run.Rooms.Count != 0 || _run.SpendableGold >= _run.CurrentDrawPrice) return;
            StartFreshRun();
        }

        private void LoadOptions(SavedOptions options)
        {
            if (options == null) return;
            _automation.StartNextRound = options.StartNextRound;
            _automation.PromoteRoom = options.PromoteRoom;
            _automation.ReforgeRoom = options.ReforgeRoom;
            _automation.TargetCard = options.TargetCard;
            _automation.ChooseRelic = options.ChooseRelic;
            if (Enum.IsDefined(typeof(RelicEffect), options.RelicPriority)) _automation.RelicPriority = options.RelicPriority;
            _automation.Speed = options.Speed == 2 || options.Speed == 4 ? options.Speed : 1;
            _sound = options.Sound;
        }

        private void Persist()
        {
            if (UnityEngine.Application.isBatchMode || _profile == null || _run == null) return;
            try
            {
                GameSaveStore.Write(GameSaveStore.DefaultPath, new GameSaveData
                {
                    Run = _run.Capture(), LastPrestigeReward = _lastPrestigeReward, Stones = _profile.Stones,
                    BestRound = _profile.BestRound, CompletedRuns = _profile.CompletedRuns, UpgradeLevels = _profile.CopyLevels(),
                    Options = new SavedOptions { StartNextRound = _automation.StartNextRound, PromoteRoom = _automation.PromoteRoom,
                        ReforgeRoom = _automation.ReforgeRoom, TargetCard = _automation.TargetCard, ChooseRelic = _automation.ChooseRelic,
                        RelicPriority = _automation.RelicPriority, Speed = _automation.Speed, Sound = _sound }
                });
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("던전 진행 데이터를 저장할 수 없습니다.");
            }
        }

        private void OnApplicationQuit() => Persist();

        private void OnEnable() => _escapeMenu?.Enable();
        private void OnDisable() => _escapeMenu?.Disable();

        private void OnEscape(InputAction.CallbackContext context)
        {
            if (_guide != null)
            {
                Destroy(_guide);
                _guide = null;
                return;
            }
            if (_settings != null) ToggleSettings();
        }

        private void ChangeSpeed()
        {
            _automation.Speed = _automation.Speed == 4 ? 1 : _automation.Speed * 2;
            _speedText.text = $"{_automation.Speed}×";
            Persist();
        }

        private string SoundLabel() => _sound ? "음향 켬" : "음향 끔";

        private void ToggleSound()
        {
            _sound = !_sound;
            _soundText.text = SoundLabel();
            Persist();
        }

        private void PauseAutomation()
        {
            _automation.StartNextRound = false;
        }

        private void OpenCampaign(bool inventory, bool expandMerchant = false)
        {
            if (_run.ActiveCombat == null) _growthHud.Open();
            _campaignHud.Open(inventory, expandMerchant);
        }

        private void OpenGuide(bool codex)
        {
            CloseSettings();
            if (_guide != null) Destroy(_guide);
            _guide = DungeonGuideHud.Open((RectTransform)transform, _font, _art, codex,
                () => Destroy(_guide), () => { Destroy(_guide); OpenCampaign(true); });
        }

        private void BeginFight()
        {
            if (!_run.CanStartCombat) return;
            _run.AutomateMaintenance(_automation);
            if (!_run.TryStartCombat(out _)) return;
            var wave = _run.ActiveWaves[_run.ActiveWaves.Count - 1];
            _run.TryAdvanceWave(wave);
            _profile.RecordRound(wave.Round);
            _campaignHud.Close();
            var startPlayback = _focusedWave == null;
            if (startPlayback) FocusWave(wave);
            else _growthHud.Open();
            if (_run.RelicChoices.Count != 0 || _run.HasMerchant) OpenCampaign(false);
            Persist();
            if (startPlayback) StartCoroutine(Play());
        }

        private void FocusWave(DungeonWave wave)
        {
            _focusedWave = wave;
            var battle = wave.Combat;
            CreateBoard(battle.Definition);
            _hud.ShowEncounter(battle.RoomIndex);
            _growthHud.Open(clearFeedback: true);
            _growthHud.FocusCombat(battle);
            _tokens.Clear();
            foreach (var hero in battle.Heroes)
            {
                var token = _hud.AddHero(hero, showCurrentHealth: true);
                token.anchoredPosition = _hud.GetHeroPosition(hero.Id, battle.RoomIndex);
                token.gameObject.SetActive(hero.Outcome == HeroOutcome.Active);
                _tokens.Add(hero.Id, token);
            }
            _hud.Show(battle, _run.Gold, _run.CoreHealth, _run.MaxCoreHealth, wave.Round, _profile.BestRound);
        }

        private IEnumerator Play()
        {
            while (_run.ActiveWaves.Count > 0)
            {
                while (IsCombatPaused) yield return null;
                var wave = _focusedWave;
                var combat = wave.Combat;
                var moving = _run.ActiveWaves.ToArray();
                yield return MoveHeroes(wave);
                _hud.BeginStep();
                var goldBefore = combat.Gold;
                var shownGold = 0L;
                foreach (var item in moving) _run.TryAdvanceWave(item);
                var layout = combat.Definition;
                _hud.UseLayout(layout);
                if (!combat.Events.Any(item => item.Kind == CombatEventKind.CardRevealed && !item.RewardOnly))
                    _growthHud.Open();
                var hitCore = false;
                for (var i = 0; i < combat.Events.Count; i++)
                {
                    var item = combat.Events[i];
                    switch (item.Kind)
                    {
                        case CombatEventKind.CardRevealed:
                            _hud.Reveal(item);
                            _growthHud.RevealSlot(layout.RoomSlots[item.RoomIndex], item);
                            _growthHud.ShowSuits(combat, layout);
                            if (!item.RewardOnly)
                                yield return WaitDuringPlay(_resultSeconds * 0.45f);
                            break;
                        case CombatEventKind.RoomAttacked:
                        case CombatEventKind.Explosion:
                        case CombatEventKind.ZoneAttacked:
                            _hud.ShowHit(item);
                            if (_sound) _audio?.Play(item.Kind);
                            yield return AnimateImpact(item);
                            break;
                        case CombatEventKind.PeriodicDamage:
                            _hud.ShowHit(item);
                            if (i + 1 == combat.Events.Count || combat.Events[i + 1].Kind != CombatEventKind.PeriodicDamage)
                                yield return WaitDuringPlay(_resultSeconds * 0.4f);
                            break;
                        case CombatEventKind.CoreHit:
                            hitCore = true;
                            _tokens[item.HeroId].gameObject.SetActive(false);
                            break;
                        case CombatEventKind.HeroKilled:
                            _tokens[item.HeroId].gameObject.SetActive(false);
                            break;
                        case CombatEventKind.GoldGranted:
                            shownGold += item.Amount;
                            _hud.RecordReward(item.Amount, Math.Max(0, _run.Gold - (combat.Gold - goldBefore - shownGold)));
                            break;
                    }
                }

                _hud.Show(combat, _run.Gold, hitCore ? Math.Min(combat.CoreHealth, _run.CoreHealth) : _run.CoreHealth,
                    _run.MaxCoreHealth, wave.Round, _profile.BestRound);
                _growthHud.ShowSuits(combat, layout);
                if (_sound && hitCore)
                    _audio?.Play(combat.IsDefeated ? CombatEventKind.Defeated : CombatEventKind.CoreHit);
                if (combat.IsFinished) yield return WaitDuringPlay(_resultSeconds);
                foreach (var item in moving)
                {
                    if (!item.Combat.IsFinished) continue;
                    CompleteWave(item);
                    if (_run.CoreHealth == 0) yield break;
                }
                if (!combat.IsFinished) continue;
                _focusedWave = null;
                if (_run.ActiveWaves.Count > 0) FocusWave(_run.ActiveWaves[0]);
                else RefreshPlanningBoard();
            }
            if (_run.AutomationUnlocked && _automation.StartNextRound && _run.CanStartCombat)
                yield return StartAutomaticWave();
        }

        private void CompleteWave(DungeonWave wave)
        {
            var hadReward = _run.RelicChoices.Count > 0 || _run.HasMerchant;
            if (!_run.TrySettleCombat(wave)) return;
            var combat = wave.Combat;
            var killed = combat.Heroes.Count(hero => hero.Outcome == HeroOutcome.Killed);
            var escaped = combat.Heroes.Count(hero => hero.Outcome == HeroOutcome.Escaped);
            var bonusStones = _run.CollectGrandChampionBonus(_profile, _prestigeRules);
            var bonus = bonusStones > 0 ? $" · 초월석 +{CombatMath.FormatCompact(bonusStones)}" : "";
            _growthHud.ShowRecent($"{wave.Round}라운드 · 처치 {killed} · 돌파 {escaped}\n획득 골드 {CombatMath.FormatCompact(combat.Gold)}{bonus}");
            _run.AutomateRelic(_automation);
            _run.TrySettlePrestige(_profile, _prestigeRules, out _lastPrestigeReward);
            Persist();
            _hud.ShowProfile(_profile.Stones);
            _prestigeButton.gameObject.SetActive(_run.CoreHealth == 0);
            if (_run.CoreHealth == 0)
            {
                _focusedWave = null;
                _campaignHud.Close();
                _growthHud.Close();
                PauseAutomation();
                _prestigeHud.Open(_lastPrestigeReward, _run.Rules.MaxSlots - _baseSlots);
                return;
            }
            _hud.ShowResources(_run.CoreHealth, _run.MaxCoreHealth, _run.Gold);
            _growthHud.Open();
            if (!hadReward && (_run.RelicChoices.Count != 0 || _run.HasMerchant))
            {
                PauseAutomation();
                OpenCampaign(false);
            }
            else
            {
                _campaignHud.RefreshMerchant();
            }
        }

        private IEnumerator StartAutomaticWave()
        {
            yield return WaitDuringPlay(0.8f);
            if (_run.ActiveWaves.Count == 0 && _run.AutomationUnlocked && _automation.StartNextRound && _run.CanStartCombat)
                BeginFight();
        }

        private IEnumerator WaitDuringPlay(float seconds)
        {
            var elapsed = 0f;
            while (elapsed < seconds || IsCombatPaused)
            {
                yield return null;
                if (!IsCombatPaused) elapsed += Time.unscaledDeltaTime * _automation.Speed;
            }
        }

        private IEnumerator MoveHeroes(DungeonWave wave)
        {
            var combat = wave.Combat;
            var elapsed = 0f;
            var moved = false;
            while (elapsed < _travelSeconds)
            {
                if (IsCombatPaused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.unscaledDeltaTime * _automation.Speed;
                var progress = Mathf.SmoothStep(0f, 1f, elapsed / _travelSeconds);
                if (!moved && progress >= 0.5f)
                {
                    _hud.PreviewDestination(_run.GetNextCombatSlot(wave));
                    moved = true;
                }
                foreach (var hero in combat.Heroes)
                {
                    if (hero.Outcome == HeroOutcome.Active)
                    {
                        var from = _hud.GetHeroPosition(hero.Id, combat.RoomIndex);
                        var to = _hud.GetHeroPosition(hero.Id, 0);
                        var enterFromLeft = _hud.GetHeroPosition(hero.Id, -1);
                        var exitRight = new Vector2(430 + (to.x + 120) * 0.6f, to.y);
                        _tokens[hero.Id].anchoredPosition = combat.RoomIndex < 0
                            ? Vector2.Lerp(from, to, progress)
                            : progress < 0.5f ? Vector2.Lerp(from, exitRight, progress * 2)
                            : Vector2.Lerp(enterFromLeft, to, (progress - 0.5f) * 2);
                    }
                }
                yield return null;
            }
            while (IsCombatPaused) yield return null;
        }

        private IEnumerator AnimateImpact(CombatEvent item)
        {
            var elapsed = 0f;
            while (elapsed < _resultSeconds)
            {
                var strength = 1 - elapsed / _resultSeconds;
                _hud.AnimateImpact(item.Kind, strength);
                _growthHud.AnimateSlot(strength);
                yield return null;
                if (!IsCombatPaused) elapsed += Time.unscaledDeltaTime * _automation.Speed;
            }
            _hud.AnimateImpact(item.Kind, 0);
            _growthHud.AnimateSlot(0);
        }

        private static TMP_FontAsset LoadKoreanFont()
        {
            var font = TMP_FontAsset.CreateFontAsset("Malgun Gothic", "Regular")
                ?? TMP_FontAsset.CreateFontAsset("Apple SD Gothic Neo", "Regular")
                ?? TMP_FontAsset.CreateFontAsset("Noto Sans CJK KR", "Regular");
            if (font == null)
            {
                throw new InvalidOperationException("던전 UI에 사용할 한국어 시스템 글꼴을 찾을 수 없습니다.");
            }
            return font;
        }

        private void OnDestroy()
        {
            _escapeMenu?.Dispose();
            _audio?.Destroy();
            _art?.Destroy();
            if (_font == null)
            {
                return;
            }
            foreach (var atlas in _font.atlasTextures)
            {
                if (atlas != null)
                {
                    Destroy(atlas);
                }
            }
            Destroy(_font.material);
            Destroy(_font);
        }
    }
}
