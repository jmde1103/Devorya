using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;

// 타이틀 화면의 Play / Setting 버튼 선택과
// 2단계 클릭 실행 흐름을 관리한다.
public class TitleMenuController : MonoBehaviour
{
    [Header("Scene Transition")]

    // Play 실행 후 씬 이동 전에 사용할
    // 전체 화면 전환 애니메이션
    [SerializeField]
    private TitleSceneTransitionController
    sceneTransitionController;

    [Header("Play Button")]

    [SerializeField]
    private Button playButton;

    // Play 버튼 위치
    [SerializeField]
    private RectTransform playButtonRect;

    // Play 기본 부유 / 선택 확대 애니메이션
    [SerializeField]
    private TitleMenuButtonAnimation playButtonAnimation;

    // Play 선택 시 노이즈 애니메이션
    [SerializeField]
    private PopupOpenAnimator playPopupOpenAnimator;


    [Header("Play Pixel Patterns")]

    // Play 주변 픽셀 배치 형태 3가지
    [SerializeField]
    private List<TitleFloatingPixelEffect.PixelPattern>
        playPixelPatterns =
            new List<TitleFloatingPixelEffect.PixelPattern>();


    [Header("Setting Button")]

    [SerializeField]
    private Button settingButton;

    // Setting 버튼 위치
    [SerializeField]
    private RectTransform settingButtonRect;

    // Setting 기본 부유 / 선택 확대 애니메이션
    [SerializeField]
    private TitleMenuButtonAnimation settingButtonAnimation;

    // Setting 선택 시 노이즈 애니메이션
    [SerializeField]
    private PopupOpenAnimator settingPopupOpenAnimator;


    [Header("Setting Pixel Patterns")]

    // Setting 주변 픽셀 배치 형태 3가지
    [SerializeField]
    private List<TitleFloatingPixelEffect.PixelPattern>
        settingPixelPatterns =
            new List<TitleFloatingPixelEffect.PixelPattern>();


    [Header("Floating Pixels")]

    // 화면 전체 검은 픽셀 관리
    [SerializeField]
    private TitleFloatingPixelEffect floatingPixelEffect;


    [Header("Play Destination")]

    // Play 클릭 실행 시 사용할 StageBattleData
    [SerializeField]
    private StageBattleData playStageBattleData;

    // 이동할 씬 이름
    [SerializeField]
    private string playSceneName;


    [Header("Setting Destination")]
    // <변경부분> Setting 버튼을 두 번째 클릭했을 때
    // 이동할 PVP 전투 Scene 이름.
    //
    // 기본값은 현재 PVP Scene인 BattleScenePVP를 사용한다.
    [SerializeField]
    private string settingSceneName =
        "BattleScenePVP";


    // 현재 선택된 메뉴
    private TitleMenuType selectedMenu =
        TitleMenuType.None;

    // 씬 이동 중 중복 클릭 방지
    private bool isLoadingScene;

    [SerializeField, InspectorName("튜토리얼 선택창")]
    private TutorialChoicePopup tutorialChoicePopup;

    // <변경부분>
    // 새 게임 시작 시 RunState에 최초 저장할 플레이어 편성 데이터.
    // 타이틀 Inspector에서 PieceFormationData 에셋을 연결한다.
    [Header("새 게임 초기 피스 편성")]
    [SerializeField, InspectorName("초기 플레이어 편성 데이터")]
    private PieceFormationData initialPlayerFormationData;

    [SerializeField, InspectorName("부팅 컷씬")]
    private TextCutsceneData bootCutsceneData;
    [SerializeField, InspectorName("튜토리얼 생략 후 씬")]
    private string skipTutorialSceneName = "WorldMapScene";
    [SerializeField, InspectorName("스킵 후 이벤트 씬 데이터 (선택)")]
    private EventSceneData skipEventSceneData;
    [SerializeField, InspectorName("스킵 후 월드맵 이벤트 데이터 (선택)")]
    private WorldMapEventData skipWorldMapEventData;
    [Header("엔드 타이머")]
    [SerializeField, Min(1), InspectorName("초기 엔드 타이머 사이클")]
    private int initialEndTimerCycles = 15;
    [SerializeField, Range(0, RunStateManager.EndTimerTicksPerCycle - 1), InspectorName("시작 눈금")]
    private int initialEndTimerTick = 0;
    [Header("엔드 스테이지")]
    [SerializeField, InspectorName("엔드 스테이지 전투 데이터")]
    private StageBattleData endStageBattleData;
    [SerializeField, InspectorName("엔드타이머 종료 후 이동 유형")]
    private EndTimerDestinationType endTimerDestination;
    [SerializeField, InspectorName("종료 이벤트 데이터")]
    private EventSceneData endEventSceneData;
    [SerializeField, InspectorName("종료 이벤트 씬 이름")]
    private string endEventSceneName = "EventScene";

    [SerializeField, InspectorName("엔드 스테이지 씬 이름")]
    private string endStageBattleSceneName = "BattleScene";
    private bool isChoosingTutorial;


    private enum TitleMenuType
    {
        None,
        Play,
        Setting
    }


    private void Awake()
    {
        // Play 버튼 이벤트 연결
        if (playButton != null)
        {
            playButton.onClick.RemoveListener(
                OnClickPlay
            );

            playButton.onClick.AddListener(
                OnClickPlay
            );
            var hover = playButton.GetComponent<TitlePlayHoverHandler>();
            if (hover == null) hover = playButton.gameObject.AddComponent<TitlePlayHoverHandler>();
            hover.Initialize(this);
        }


        // Setting 버튼 이벤트 연결
        if (settingButton != null)
        {
            settingButton.onClick.RemoveListener(
                OnClickSetting
            );

            settingButton.onClick.AddListener(
                OnClickSetting
            );
            var hover = settingButton.GetComponent<TitlePlayHoverHandler>();
            if (hover == null) hover = settingButton.gameObject.AddComponent<TitlePlayHoverHandler>();
            hover.Initialize(this, true);
        }
    }


    // =========================================================
    // PLAY
    // =========================================================

    private void OnClickPlay()
    {
        if (isLoadingScene || isChoosingTutorial) return;
        // Mobile keeps the original select-then-confirm interaction.
        if (Application.isMobilePlatform && selectedMenu != TitleMenuType.Play)
        {
            SelectPlay();
            return;
        }
        // Desktop can activate directly, including keyboard input without hover.
        if (selectedMenu != TitleMenuType.Play) SelectPlay();
        ConfirmPlay();
    }

    public void OnPlayPointerEnter()
    {
        if (Application.isMobilePlatform || isLoadingScene || isChoosingTutorial || playButton == null || !playButton.IsInteractable()) return;
        if (selectedMenu != TitleMenuType.Play) SelectPlay();
    }

    public void OnPlayPointerExit()
    {
        // Touch-generated pointer exit must not clear the first-tap selection.
        if (!Application.isMobilePlatform && selectedMenu == TitleMenuType.Play) OnClickBackground();
    }

    // Reuse the existing particle, color and scale selection animation.
    private void SelectPlay()
    {
        // 다른 메뉴가 선택되어 있었다면
        // 버튼 확대 상태만 먼저 초기화
        ResetCurrentButtonSelection();


        selectedMenu =
            TitleMenuType.Play;


        // 검은 픽셀을 Play 쪽으로 집결
        // 패턴 3개 중 하나는 내부에서 랜덤 선택
        if (floatingPixelEffect != null &&
            playButtonRect != null)
        {
            floatingPixelEffect.GatherTo(
                playButtonRect,
                playPixelPatterns
            );
        }


        // 기존 PopupOpenAnimationData 기반
        // 노이즈 깜빡임 실행
        if (playPopupOpenAnimator != null)
        {
            playPopupOpenAnimator.PlayOpen();
        }


        // Play 버튼 확대
        if (playButtonAnimation != null)
        {
            playButtonAnimation.PlaySelectAnimation();
        }


        Debug.Log(
            "타이틀 PLAY 선택: " +
            "클릭하면 실행됩니다."
        );
    }


    // Play 클릭 실행
    private void ConfirmPlay()
    {
        if (playStageBattleData == null)
        {
            Debug.LogError(
                "타이틀 PLAY 실행 실패: " +
                "Play Stage Battle Data가 연결되지 않았습니다."
            );

            return;
        }


        if (string.IsNullOrWhiteSpace(
                playSceneName))
        {
            Debug.LogError(
                "타이틀 PLAY 실행 실패: " +
                "Play Scene Name이 비어 있습니다."
            );

            return;
        }


        if (isLoadingScene || isChoosingTutorial)
        {
            return;
        }


        if (tutorialChoicePopup != null)
        {
            isChoosingTutorial = true;
            tutorialChoicePopup.Show(OnTutorialChosen);
            return;
        }
        OnTutorialChosen(true);
    }

    private void OnTutorialChosen(bool playTutorial)
    {
        if (isLoadingScene)
        {
            return;
        }

        isChoosingTutorial = false;

        // <변경부분>
        // 기존 런을 초기화하기 전에
        // 최초 플레이어 편성 데이터가 정상인지 확인한다.
        if (initialPlayerFormationData == null)
        {
            Debug.LogError(
                "[TitleMenuController] 새 게임 시작 실패: " +
                "초기 플레이어 편성 데이터가 연결되지 않았습니다."
            );

            return;
        }

        if (initialPlayerFormationData.spawnMode != PieceFormationSpawnMode.Manual ||
            initialPlayerFormationData.IsValid() == false)
        {
            Debug.LogError(
                "[TitleMenuController] 새 게임 시작 실패: " +
                "유효한 Manual 모드의 초기 플레이어 편성이 필요합니다."
            );

            return;
        }

        // <변경부분>
        // 기존 새 Run 초기화 및 엔드 타이머 설정은 유지한다.
        RunStateManager.ResetCurrentRun();

        RunStateManager.SetNewRunEndTimer(
            initialEndTimerCycles,
            initialEndTimerTick,
            endStageBattleData,
            endStageBattleSceneName,
            endTimerDestination,
            endEventSceneData,
            endEventSceneName
        );

        // <변경부분>
        // 튜토리얼 진행 여부와 관계없이
        // 새 게임 시작 시 최초 플레이어 편성을 RunState에 저장한다.
        RunStateManager runStateManager =
            RunStateManager.Instance;

        if (runStateManager == null)
        {
            Debug.LogError(
                "[TitleMenuController] 새 게임 시작 실패: " +
                "RunStateManager가 생성되지 않았습니다."
            );

            return;
        }

        bool initialized =
            runStateManager.EnsureInitialPlayerPiecesFromFormation(
                initialPlayerFormationData
            );

        if (initialized == false)
        {
            Debug.LogError(
                "[TitleMenuController] 새 게임 시작 실패: " +
                "초기 플레이어 편성을 저장하지 못했습니다."
            );

            return;
        }

        Debug.Log(
            "[TitleMenuController] 최초 플레이어 편성 준비 완료: " +
            $"{runStateManager.GetPlayerPieceCount()}개"
        );

        // 기존 튜토리얼 Yes/No 분기 및 컷씬 설정 유지
        TextCutsceneRuntimeState.SetPendingCutsceneData(
            bootCutsceneData, playTutorial ? null : skipTutorialSceneName,
            playTutorial ? null : skipEventSceneData,
            playTutorial ? null : skipWorldMapEventData
        );

        isLoadingScene = true;

        // 바로 Scene을 불러오지 않고
        // 전환 애니메이션부터 실행
        StartCoroutine(
            PlaySceneTransitionRoutine()
        );
    }


    // =========================================================
    // PLAY SCENE TRANSITION
    // =========================================================

    // 전체 화면 확대 + 뿌연 Fade 효과가 끝난 후
    // 실제 Battle Scene으로 이동한다.
    private IEnumerator PlaySceneTransitionRoutine()
    {
        // =========================================================
        // StageBattleData 전달 로직
        //
        // 현재 프로젝트의 WorldMapRuntimeState 최신 구조에 맞춰
        // Scene Load 전에 이 위치에서 StageBattleData를 전달한다.
        // =========================================================


        // 전환 애니메이션 실행
        if (sceneTransitionController != null)
        {
            yield return
                sceneTransitionController
                    .PlayTransition();
        }


        Debug.Log(
            $"타이틀 PLAY 씬 이동: {playSceneName}"
        );


        // 화면이 완전히 덮인 다음 Scene 변경
        SceneManager.LoadScene(
            playSceneName
        );
    }


    // =========================================================
    // SETTING
    // =========================================================

    private void OnClickSetting()
    {
        if(isLoadingScene || isChoosingTutorial)return;
        if(Application.isMobilePlatform && selectedMenu!=TitleMenuType.Setting){SelectSetting();return;}
        if(selectedMenu!=TitleMenuType.Setting)SelectSetting();
        ConfirmSetting();
    }
    public void OnSettingPointerEnter()
    {
        if(Application.isMobilePlatform || isLoadingScene || isChoosingTutorial || settingButton==null || !settingButton.IsInteractable())return;
        if(selectedMenu!=TitleMenuType.Setting)SelectSetting();
    }
    public void OnSettingPointerExit()
    {
        if(!Application.isMobilePlatform && selectedMenu==TitleMenuType.Setting)OnClickBackground();
    }
    private void SelectSetting()
    {
        ResetCurrentButtonSelection();


        selectedMenu =
            TitleMenuType.Setting;


        // Setting용 3가지 패턴 중
        // 하나를 랜덤 선택해 픽셀 이동
        if (floatingPixelEffect != null &&
            settingButtonRect != null)
        {
            floatingPixelEffect.GatherTo(
                settingButtonRect,
                settingPixelPatterns
            );
        }


        // Setting 버튼 노이즈
        if (settingPopupOpenAnimator != null)
        {
            settingPopupOpenAnimator.PlayOpen();
        }


        // Setting 버튼 확대
        if (settingButtonAnimation != null)
        {
            settingButtonAnimation.PlaySelectAnimation();
        }


        Debug.Log(
            "타이틀 SETTING 선택"
        );
    }


    private void ConfirmSetting()
    {
        // <변경부분> 이동할 PVP Scene 이름이
        // 비어 있으면 Scene 전환을 실행하지 않는다.
        if (string.IsNullOrWhiteSpace(
                settingSceneName))
        {
            Debug.LogError(
                "타이틀 SETTING 실행 실패: " +
                "Setting Scene Name이 비어 있습니다."
            );

            return;
        }

        // <변경부분> Scene 전환이 이미 시작됐다면
        // 중복 클릭으로 Coroutine이 여러 번 실행되지 않도록 막는다.
        if (isLoadingScene || isChoosingTutorial)
        {
            return;
        }

        isLoadingScene =
            true;

        // <변경부분> Setting 두 번째 클릭 시
        // 바로 Scene을 바꾸지 않고
        // 기존 Play 버튼과 동일한
        // 확대 + Black Fade 전환 연출부터 실행한다.
        StartCoroutine(
            SettingSceneTransitionRoutine()
        );
    }


    // =========================================================
    // SETTING SCENE TRANSITION
    // =========================================================

    // <변경부분> Setting 두 번째 클릭 이후
    // 기존 타이틀 화면 전환 효과를 끝까지 재생한 뒤
    // BattleScenePVP로 이동한다.
    private IEnumerator SettingSceneTransitionRoutine()
    {
        // <변경부분> Play에서 사용하던 것과 동일한
        // 화면 전체 확대 + Black Fade 효과를 재사용한다.
        if (sceneTransitionController != null)
        {
            yield return
                sceneTransitionController
                    .PlayTransition();
        }

        Debug.Log(
            $"타이틀 SETTING 씬 이동: " +
            $"{settingSceneName}"
        );

        // <변경부분> 화면 전환 연출이 끝난 뒤
        // PVP Battle Scene으로 이동한다.
        SceneManager.LoadScene(
            settingSceneName
        );
    }


    // =========================================================
    // BACKGROUND
    // =========================================================


    // =========================================================
    // BACKGROUND
    // =========================================================

    // Play / Setting이 아닌 화면 영역을 클릭했을 때 호출
    public void OnClickBackground()
    {
        if (isLoadingScene || isChoosingTutorial)
        {
            return;
        }


        // 아무 것도 선택되지 않았다면 처리하지 않음
        if (selectedMenu ==
            TitleMenuType.None)
        {
            return;
        }


        // 선택된 버튼 크기를 원래대로 복구
        ResetCurrentButtonSelection();


        // 모든 픽셀을
        // 원래 위치 + Alpha 1로 복귀
        if (floatingPixelEffect != null)
        {
            floatingPixelEffect.ResetToDefault();
        }


        selectedMenu =
            TitleMenuType.None;


        Debug.Log(
            "타이틀 메뉴 선택 해제"
        );
    }


    // =========================================================
    // SELECTION RESET
    // =========================================================

    // 현재 선택된 버튼의 확대 상태만 해제한다.
    // 픽셀은 새 버튼으로 바로 이동해야 하므로
    // 여기서는 ResetToDefault를 실행하지 않는다.
    private void ResetCurrentButtonSelection()
    {
        switch (selectedMenu)
        {
            case TitleMenuType.Play:

                if (playButtonAnimation != null)
                {
                    playButtonAnimation.ResetSelection();
                }

                break;


            case TitleMenuType.Setting:

                if (settingButtonAnimation != null)
                {
                    settingButtonAnimation.ResetSelection();
                }

                break;
        }
    }
}