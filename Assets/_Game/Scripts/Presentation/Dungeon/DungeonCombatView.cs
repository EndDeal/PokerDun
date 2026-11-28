using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Infrastructure.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
        private DungeonCombat _combat;
        private DungeonDefinition _definition;
        private DungeonRun _run;
        private DungeonHud _hud;
        private TMP_FontAsset _font;
        private GrowthHud _growthHud;
        private CampaignHud _campaignHud;
        private Button _prestigeButton;
        private RectTransform _settings;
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
                    () => _settings.gameObject.SetActive(!_settings.gameObject.activeSelf), true, out _);
                GrowthHud.CreateButton(_controls, _font, "Codex", "도감", 733, 459, 100, 44,
                    () => OpenGuide(true), true, out _);
                GrowthHud.CreateButton(_controls, _font, "Battle Speed", $"{_automation.Speed}×", 616, 459, 100, 44,
                    ChangeSpeed, true, out _speedText);
                _settings = DungeonHud.Block(_controls, "Settings Panel", 730, 375, 351, 109,
                    new Color32(25, 44, 46, 255)).rectTransform;
                GrowthHud.CreateButton(_settings, _font, "Sound", SoundLabel(), 0, 25, 317, 40, ToggleSound, true, out _soundText);
                GrowthHud.CreateButton(_settings, _font, "Help", "도움말", -79, -23, 148, 40, () => OpenGuide(false), true, out _);
                GrowthHud.CreateButton(_settings, _font, "Automation", "자동화", 79, -23, 148, 40, () =>
                {
                    _settings.gameObject.SetActive(false);
                    _growthHud.ToggleAutomation();
                }, true, out _);
                _settings.gameObject.SetActive(false);
                _prestigeButton = GrowthHud.CreateButton(_controls, _font, "Prestige", "초월 정산", 730, 350, 160, 40,
                    () => _prestigeHud.Open(_lastPrestigeReward, _run.Rules.MaxSlots - _baseSlots), true, out _);
                _prestigeHud = new PrestigeHud((RectTransform)transform, _font, _profile, _prestigeRules,
                    () => StartNewRun(), Persist);
                StartNewRun(save);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void StartNewRun(GameSaveData save = null)
        {
            _prestigeHud.Close();
            _growthHud?.Destroy();
            _campaignHud?.Destroy();
            _definition = _data.LoadDefinition();
            _baseSlots = _definition.SlotCount;
            _run = _data.CreateRun(_definition, _profile.GetBonuses(_prestigeRules));
            TryRestore(save);
            if (_run.CollectGrandChampionBonus(_profile, _prestigeRules) > 0) Persist();
            _growthHud = new GrowthHud((RectTransform)transform, _font, _art, _run, _definition.Cards,
                BeginFight, () => OpenCampaign(false, expandMerchant: true), RestartEmptyRun, _automation, OnManagementChanged, slot =>
                {
                    if (_run.ActiveCombat == null) _hud.ShowSlotPreview(slot);
                });
            _controls.SetAsLastSibling();
            _campaignHud = new CampaignHud((RectTransform)transform, _font, _run, () =>
            {
                _campaignHud.Close();
                if (_run.ActiveCombat == null) RefreshPlanningBoard();
                _growthHud.Open();
            }, OnCampaignChanged);
            RefreshPlanningBoard();
            _prestigeButton.gameObject.SetActive(_run.CoreHealth == 0);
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
                _run = _data.CreateRun(_definition, _profile.GetBonuses(_prestigeRules));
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
            if (!_run.CanManage || _run.Rooms.Count != 0 || _run.Gold >= _run.CurrentDrawPrice) return;
            PauseAutomation();
            StartNewRun();
            Persist();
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
            _settings.gameObject.SetActive(false);
            if (_guide != null) Destroy(_guide);
            _guide = DungeonGuideHud.Open((RectTransform)transform, _font, _art, codex,
                () => Destroy(_guide), () => { Destroy(_guide); OpenCampaign(true); });
        }

        private void BeginFight()
        {
            if (!_run.CanManage || !_run.HasPlacedRooms) return;
            _run.AutomateMaintenance(_automation);
            _profile.RecordRound(_run.Round);
            Persist();
            if (!_run.TryStartCombat(out var definition))
            {
                return;
            }
            _definition = definition;
            _combat = _run.ActiveCombat;
            _campaignHud.Close();
            CreateBoard(_definition);
            _hud.ShowEncounter(-1);
            _growthHud.Open(clearFeedback: true);
            _tokens.Clear();
            StartCoroutine(Play());
        }

        private IEnumerator Play()
        {
            while (!_combat.IsFinished)
            {
                if (_combat.Step > 0) yield return MoveHeroes();
                _hud.BeginStep();
                var goldBefore = _combat.Gold;
                var shownGold = 0L;
                _combat.TryAdvance(_combat.Step);
                var hitCore = false;
                for (var i = 0; i < _combat.Events.Count; i++)
                {
                    var item = _combat.Events[i];
                    switch (item.Kind)
                    {
                        case CombatEventKind.HeroSpawned:
                            _tokens.Add(item.HeroId, _hud.AddHero(_combat.Heroes[item.HeroId - 1]));
                            break;
                        case CombatEventKind.CardRevealed:
                            _hud.Reveal(item);
                            _growthHud.RevealSlot(_definition.RoomSlots[item.RoomIndex], item);
                            _growthHud.ShowSuits(_combat, _definition);
                            if (!item.RewardOnly)
                                yield return new WaitForSecondsRealtime(_resultSeconds * 0.45f / _automation.Speed);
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
                            if (i + 1 == _combat.Events.Count || _combat.Events[i + 1].Kind != CombatEventKind.PeriodicDamage)
                                yield return new WaitForSecondsRealtime(_resultSeconds * 0.4f / _automation.Speed);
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
                            _hud.RecordReward(item.Amount, Math.Max(0, _run.Gold - (_combat.Gold - goldBefore - shownGold)));
                            break;
                    }
                }

                _hud.Show(_combat, _run.Gold, _run.MaxCoreHealth, _run.Round, _profile.BestRound);
                _growthHud.ShowSuits(_combat, _definition);
                if (_sound && hitCore)
                    _audio?.Play(_combat.IsDefeated ? CombatEventKind.Defeated : CombatEventKind.CoreHit);
            }
            yield return new WaitForSecondsRealtime(_resultSeconds / _automation.Speed);
            var killed = _combat.Heroes.Count(hero => hero.Outcome == HeroOutcome.Killed);
            var escaped = _combat.Heroes.Count(hero => hero.Outcome == HeroOutcome.Escaped);
            var round = _run.Round;
            _run.TrySettleCombat();
            var bonusStones = _run.CollectGrandChampionBonus(_profile, _prestigeRules);
            var bonus = bonusStones > 0 ? $" · 초월석 +{bonusStones:N0}" : "";
            _growthHud.ShowRecent($"{round}라운드 · 처치 {killed} · 돌파 {escaped}\n획득 골드 {_combat.Gold:N0}{bonus}");
            _run.AutomateRelic(_automation);
            _run.TrySettlePrestige(_profile, _prestigeRules, out _lastPrestigeReward);
            Persist();
            if (!_combat.IsDefeated) RefreshPlanningBoard();
            _hud.ShowProfile(_profile.Stones);
            _prestigeButton.gameObject.SetActive(_combat.IsDefeated);
            if (_combat.IsDefeated)
            {
                _growthHud.Close();
                PauseAutomation();
                _prestigeHud.Open(_lastPrestigeReward, _run.Rules.MaxSlots - _baseSlots);
                yield break;
            }
            _growthHud.Open();
            if (_run.RelicChoices.Count != 0 || _run.HasMerchant)
            {
                PauseAutomation();
                OpenCampaign(false);
            }
            else if (_automation.StartNextRound && _run.CanManage && _run.HasPlacedRooms)
            {
                yield return new WaitForSecondsRealtime(0.8f / _automation.Speed);
                if (_automation.StartNextRound && _run.CanManage)
                    BeginFight();
            }
        }

        private IEnumerator MoveHeroes()
        {
            var elapsed = 0f;
            var nextRoom = _combat.RoomIndex + 1;
            while (elapsed < _travelSeconds)
            {
                elapsed += Time.unscaledDeltaTime * _automation.Speed;
                var progress = Mathf.SmoothStep(0f, 1f, elapsed / _travelSeconds);
                if (progress >= 0.5f) _hud.ShowEncounter(nextRoom);
                foreach (var hero in _combat.Heroes)
                {
                    if (hero.Outcome == HeroOutcome.Active)
                    {
                        var from = _hud.GetHeroPosition(hero.Id, _combat.RoomIndex);
                        var to = _hud.GetHeroPosition(hero.Id, nextRoom);
                        var door = new Vector2(390 + (to.x - 142) * 0.6f, to.y);
                        _tokens[hero.Id].anchoredPosition = _combat.RoomIndex < 0
                            ? Vector2.Lerp(from, to, progress)
                            : progress < 0.5f ? Vector2.Lerp(from, door, progress * 2)
                            : Vector2.Lerp(door, to, (progress - 0.5f) * 2);
                    }
                }
                yield return null;
            }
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
                elapsed += Time.unscaledDeltaTime * _automation.Speed;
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
