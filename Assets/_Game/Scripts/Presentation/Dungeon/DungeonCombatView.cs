using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
        private Button _manageButton;
        private TMP_Text _manageText;
        private PrestigeRules _prestigeRules;
        private PrestigeProgress _profile;
        private PrestigeHud _prestigeHud;
        private long _lastPrestigeReward;
        private int _baseSlots;
        private readonly AutomationSettings _automation = new AutomationSettings();
        private Button _pauseAutomation;
        private TMP_Text _speedText;
        private TMP_Text _soundText;
        private bool _sound = true;
        private DungeonRunSnapshot _lastSavedRun;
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
                var controls = DungeonHud.Rect((RectTransform)transform, "Dungeon Controls", 0, 0, 1640, 860);
                _manageButton = GrowthHud.CreateButton(controls, _font, "Management", "정비 · 상점", 685, 285, 230, 54,
                    OpenManagement, true, out _manageText);
                GrowthHud.CreateButton(controls, _font, "Battle Speed", $"{_automation.Speed}×", 510, 285, 92, 54, ChangeSpeed, true, out _speedText);
                GrowthHud.CreateButton(controls, _font, "Sound", SoundLabel(), 403, 285, 108, 54, ToggleSound, true, out _soundText);
                _pauseAutomation = GrowthHud.CreateButton(controls, _font, "Pause Automation", "자동 진행 정지", 246, 285,
                    180, 54, PauseAutomation, true, out _);
                _pauseAutomation.gameObject.SetActive(false);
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
            var restored = TryRestore(save);
            _growthHud = new GrowthHud((RectTransform)transform, _font, _run, _definition.Cards,
                BeginFight, OpenCampaign, _automation, Persist);
            _campaignHud = new CampaignHud((RectTransform)transform, _font, _run, () =>
            {
                _campaignHud.Close();
                _growthHud.Open();
                }, Persist);
            if (!restored)
            {
                BeginFight();
                return;
            }
            var layout = _run.CoreHealth > 0 ? _run.InspectLayout() : _definition;
            _hud = new DungeonHud((RectTransform)transform, _font, layout, _art);
            _hud.ShowIdle(_run.CoreHealth, _run.MaxCoreHealth, _run.Gold, _run.Round, _profile.BestRound);
            _manageText.text = _run.CoreHealth == 0 ? "초월 정산" : "정비 · 상점";
            _manageButton.gameObject.SetActive(true);
            if (_run.RelicChoices.Count != 0 || _run.HasMerchant) OpenCampaign(false);
            else if (_run.CoreHealth == 0) _prestigeHud.Open(_lastPrestigeReward, _run.Rules.MaxSlots - _baseSlots);
            else _growthHud.Open();
        }

        private bool TryRestore(GameSaveData save)
        {
            _lastSavedRun = null;
            _lastPrestigeReward = 0;
            if (save?.Run == null) return false;
            try
            {
                _run.Restore(save.Run);
                _lastSavedRun = save.Run;
                _lastPrestigeReward = save.LastPrestigeReward;
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is FormatException ||
                                              exception is InvalidOperationException || exception is OverflowException)
            {
                Debug.LogWarning("던전 저장 데이터를 검증할 수 없어 새 런을 시작합니다.");
                _run = _data.CreateRun(_definition, _profile.GetBonuses(_prestigeRules));
                return false;
            }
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
            if (_run.ActiveCombat == null) _lastSavedRun = _run.Capture();
            try
            {
                GameSaveStore.Write(GameSaveStore.DefaultPath, new GameSaveData
                {
                    Run = _lastSavedRun, LastPrestigeReward = _lastPrestigeReward, Stones = _profile.Stones,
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

        private void OpenManagement()
        {
            PauseAutomation();
            if (_run.CoreHealth == 0)
            {
                _prestigeHud.Open(_lastPrestigeReward, _run.Rules.MaxSlots - _baseSlots);
                return;
            }
            _growthHud.Open();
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
            _pauseAutomation.gameObject.SetActive(false);
        }

        private void OpenCampaign(bool inventory)
        {
            _growthHud.Close();
            _campaignHud.Open(inventory);
        }

        private void BeginFight()
        {
            _run.AutomateMaintenance(_automation);
            if (!_run.CanManage) return;
            _profile.RecordRound(_run.Round);
            Persist();
            if (!_run.TryStartCombat(out var definition))
            {
                return;
            }
            _definition = definition;
            _combat = _run.ActiveCombat;
            _growthHud.Close();
            _campaignHud.Close();
            _manageButton.gameObject.SetActive(false);
            _pauseAutomation.gameObject.SetActive(_automation.StartNextRound);
            _hud?.Destroy();
            _hud = new DungeonHud((RectTransform)transform, _font, _definition, _art);
            _tokens.Clear();
            StartCoroutine(Play());
        }

        private IEnumerator Play()
        {
            while (!_combat.IsFinished)
            {
                if (_combat.Step > 0)
                {
                    yield return new WaitForSecondsRealtime(_resultSeconds / _automation.Speed);
                    yield return MoveHeroes();
                }

                _combat.TryAdvance(_combat.Step);
                if (_sound) _audio?.Play(_combat);
                foreach (var hero in _combat.Heroes)
                {
                    if (!_tokens.TryGetValue(hero.Id, out var token))
                    {
                        token = _hud.AddHero(hero.Id);
                        _tokens.Add(hero.Id, token);
                    }
                    token.gameObject.SetActive(hero.Outcome == HeroOutcome.Active && !_combat.IsDefeated);
                }

                HeroEncounter focused = null;
                if (_combat.Events.Count > 0)
                {
                    focused = _combat.Heroes[_combat.Events[0].HeroId - 1];
                }
                _hud.Show(_combat, _definition, focused, _run.Gold, _run.MaxCoreHealth, _run.Round, _profile.BestRound);
            }
            _run.TrySettleCombat();
            _run.AutomateRelic(_automation);
            _run.TrySettlePrestige(_profile, _prestigeRules, out _lastPrestigeReward);
            Persist();
            _manageText.text = _combat.IsDefeated ? "초월 정산" : "정비 · 상점";
            _manageButton.gameObject.SetActive(true);
            if (_run.RelicChoices.Count != 0 || _run.HasMerchant)
            {
                PauseAutomation();
                OpenCampaign(false);
            }
            else if (_automation.StartNextRound && _run.CanManage)
            {
                yield return new WaitForSecondsRealtime(0.8f / _automation.Speed);
                if (_automation.StartNextRound && _run.CanManage)
                    BeginFight();
            }
            else
            {
                _pauseAutomation.gameObject.SetActive(false);
            }
        }

        private IEnumerator MoveHeroes()
        {
            var elapsed = 0f;
            while (elapsed < _travelSeconds)
            {
                elapsed += Time.unscaledDeltaTime * _automation.Speed;
                var progress = Mathf.SmoothStep(0f, 1f, elapsed / _travelSeconds);
                foreach (var hero in _combat.Heroes)
                {
                    if (hero.Outcome == HeroOutcome.Active)
                    {
                        var from = _hud.GetPosition(hero.RoomIndex);
                        var to = _hud.GetPosition(hero.RoomIndex + 1);
                        _tokens[hero.Id].anchoredPosition = new Vector2(
                            Mathf.Lerp(from, to, progress), DungeonHud.GetHeroLane(hero.Id));
                    }
                }
                yield return null;
            }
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
