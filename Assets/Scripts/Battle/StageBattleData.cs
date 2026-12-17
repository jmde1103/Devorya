using UnityEngine;

// <변경부분> StageBattleData에서 지정하는 기물 타입 아이콘의 초기 표시 방식.
// 기존 BattleManager 버튼의 3단계 표시 모드와 일치해야 한다.
public enum StageTypeIconInitialMode
{
    All = 0,
    EnemyOnly = 1,
    SelectedOnly = 2,
    UseSavedSetting = 3
}

// <변경부분> 스테이지에서 변경한 엔드타이머를 전투 종료 후 처리하는 방식.
public enum StageEndTimerExitMode
{
    [InspectorName("전투 진입 전 시간으로 복구")]
    RestoreOriginal = 0,

    [InspectorName("변경된 시간 유지")]
    KeepChangedTime = 1
}

// <변경부분> 한 전투 스테이지의 전투 구성 데이터를 관리하는 ScriptableObject
// 타일 타입, 승패 조건, 적 편성, 적 일반스킬 랜덤 부여 규칙을 Stage 단위로 분리한다.
[CreateAssetMenu(fileName = "StageBattleData", menuName = "Devorya/Battle/Stage Battle Data")]
public class StageBattleData : ScriptableObject
{
    [Header("Stage Info")]
    // <변경부분> 스테이지 식별용 이름
    public string stageName;

    [TextArea]
    // <변경부분> 인스펙터에서만 확인하는 메모용 설명
    public string description;

    [Header("Event Sequence")]
    // <변경부분> 이 스테이지에서 실행할
    // 튜토리얼 / 전투 이벤트 / 스토리 이벤트 데이터.
    //
    // 일반 전투:
    // None
    //
    // 튜토리얼 / 이벤트 전투:
    // 사용할 EventSequenceData 연결
    //
    // BattleScene 자체에는 특정 튜토리얼 데이터를 고정하지 않고,
    // 현재 StageBattleData가 필요한 Sequence를 결정한다.
    public EventSequenceData eventSequenceData;


    [Header("Boss Battle")]

    // <변경부분>
    // 이 스테이지에서 사용할 보스 전용 전투 데이터.
    //
    // None:
    // 기존 일반 전투 및 튜토리얼 전투.
    //
    // BossBattleData 지정:
    // 해당 보스 데이터를 사용하는 보스 전투.
    //
    // 실제 보스 생성과 전투 진행은
    // 별도의 BossBattleController에서 관리한다.

    public BossBattleData bossBattleData;

    // 보스 데이터 연결 여부를 기준으로
    // 일반 전투와 보스 전투를 구분한다.

    public bool IsBossBattle =>
        bossBattleData != null;


    [Header("Type Icon Initial Mode")]
    // <변경부분> 이 스테이지 진입 시 기물 타입 아이콘의 초기 표시 상태.
    // All: 전체 표시
    // EnemyOnly: 적 기본 표시 + 선택/포커스 기물 표시
    // SelectedOnly: 기본 숨김 + 선택/포커스 기물 표시
    // UseSavedSetting: PlayerPrefs에 저장된 이전 선택 사용
    // 실제 아이콘 표시와 버튼의 다음 클릭 단계를 동일한 모드로 동기화한다.
    public StageTypeIconInitialMode initialTypeIconDisplayMode =
        StageTypeIconInitialMode.All;

    [Header("Battle UI Initial State")]
    // <변경부분>
    // 이 스테이지의 전투 UI를 숨긴 상태로 시작할지 설정한다.
    //
    // false:
    // 일반 전투 UI의 기존 표시 상태를 유지한다.
    //
    // true:
    // 전투 UI를 숨긴 상태로 시작한다.
    //
    // UI GameObject 자체는 비활성화하지 않으며,
    // BattleSetupManager가 CanvasGroup으로 표시와 입력을 제어한다.
    public bool hideBattleUIOnStart = false;

    [Header("Battle Announcement")]

    // <변경부분> 이 스테이지의 플레이어 초기 배치 완료 후
    // 실제 전투 시작 전에 재생할 Announcement 종류.
    //
    // 일반 전투:
    // BattleStart
    //
    // 보스 전투:
    // Warning
    //
    // BattleSetupManager가 이 값을 BattleManager에 전달하고,
    // BattleManager는 기존 공용 BattleAnnouncementController를 사용해 재생한다.
    public BattleAnnouncementType startAnnouncementType =
        BattleAnnouncementType.BattleStart;

    [Header("Background Map")]
    // <변경부분> 이 스테이지에서 사용할 배경 맵 데이터.
    //
    // BackgroundManager에서 제작 후 저장한 BackgroundMapData를 연결한다.
    // BattleSetupManager가 BattleScene 진입 시 이 데이터를
    // BackgroundManager에 전달하여 실제 배경과 장식물을 다시 생성한다.
    //
    // 따라서 같은 BattleScene을 사용하더라도
    // StageBattleData마다 서로 다른 배경 맵을 사용할 수 있다.
    public BackgroundMapData backgroundMapData;

    [Header("엔드타이머 시간 설정")]

    // <변경부분> 이 스테이지 진입 시 현재 런의 엔드타이머 눈금을
    // 강제로 변경할지 결정한다.
    //
    // false:
    // 일반 스테이지처럼 기존 런의 시간을 사용한다.
    //
    // true:
    // 아래에서 지정한 눈금으로 시간을 변경한다.
    [InspectorName("스테이지 시작 시 시간 강제 변경")]
    public bool forceEndTimerOnStart = false;

    // <변경부분> 엔드타이머 24눈금 중 원하는 시간대를 지정한다.
    //
    // 0~11: 낮
    // 12~23: 밤
    [InspectorName("변경할 엔드타이머 눈금 (0~23)")]
    [Range(0, 23)]
    public int forcedEndTimerTick = 18;

    // <변경부분>
    // true:
    // 전투 중 턴이 지나도 엔드타이머가 진행되지 않는다.
    //
    // false:
    // 강제로 설정한 눈금부터 기존 시간 진행 규칙을 따른다.
    [InspectorName("전투 중 시간 고정")]
    public bool freezeEndTimerDuringBattle = true;

    // <변경부분> 전투 종료 후 시간을 처리하는 방식.
    //
    // RestoreOriginal:
    // 스테이지 진입 전의 엔드타이머 상태로 복구한다.
    //
    // KeepChangedTime:
    // 스테이지에서 변경된 현재 엔드타이머 상태를 유지한다.
    [InspectorName("전투 종료 후 시간 처리")]
    public StageEndTimerExitMode endTimerExitMode =
        StageEndTimerExitMode.RestoreOriginal;

    [Header("Checker Tile Type")]
    // <변경부분> 체크무늬 A칸에 사용할 타일 타입
    // 실제 TileData는 BoardManager가 TileDatabase에서 찾아서 적용한다.
    public TileType checkerTileTypeA = TileType.Metal;

    // <변경부분> 체크무늬 B칸에 사용할 타일 타입
    // 실제 TileData는 BoardManager가 TileDatabase에서 찾아서 적용한다.
    public TileType checkerTileTypeB = TileType.MetalDark;

    [Header("Battle End Condition")]
    // <변경부분> 플레이어 진영 패배 조건
    // 기본 King 전투 예: KingDeath + AllNonKingPiecesDead
    public BattleDefeatConditionType playerDefeatCondition =
        BattleDefeatConditionType.KingDeath | BattleDefeatConditionType.AllNonKingPiecesDead;

    // <변경부분> 적 진영 패배 조건
    // King 없는 일반 전투 예: AllPiecesDead + NoActionablePieces
    public BattleDefeatConditionType enemyDefeatCondition =
        BattleDefeatConditionType.AllPiecesDead | BattleDefeatConditionType.NoActionablePieces;

    [Header("Player Formation")]
    // <변경부분> 저장된 런 기물을 사용하지 않는 스테이지에서
    // 기본적으로 생성할 플레이어 기물 편성 데이터
    public PieceFormationData playerFormationData;

    [Header("Player Run State")]
    // <변경부분> 이 스테이지에 진입할 때
    // RunStateManager에 저장된 플레이어 기물 상태를 불러올지 여부.
    //
    // 일반 전투:
    // true
    //
    // 튜토리얼 / 독립 이벤트 전투:
    // false
    public bool useRunStatePlayerPieces =
        true;

    // <변경부분> 이 스테이지에서 승리했을 때
    // 현재 플레이어 기물 상태를 RunStateManager에 저장할지 여부.
    //
    // 일반 전투:
    // true
    //
    // 튜토리얼 / 독립 이벤트 전투:
    // false
    //
    // false인 스테이지에서는 튜토리얼용 SpawnPiece,
    // 흡수, 사망, 스킬 변화 등이 기존 런의 기물 상태를 덮어쓰지 않는다.
    public bool savePlayerPiecesToRunState =
     true;

    [Header("Absorption Catalog")]
    // <변경부분> 이 스테이지에서 플레이어가 흡수한 적 기물의
    // 원본 PieceData를 이번 런의 재구성 도감에 새로 등록할지 결정한다.
    //
    // ON: 흡수 성공 시 도감에 기록한다. (기존 일반 전투 동작)
    // OFF: 이번 전투의 신규 도감 기록만 차단한다.
    //      기존 도감 기록과 실제 기물 흡수 결과는 유지한다.
    // 플레이어 기물 상태 저장 옵션과는 독립적으로 동작한다.
    [InspectorName("이 전투의 흡수 데이터를 도감에 기록")]
    [Tooltip("ON: 이 전투에서 흡수한 기물을 이번 런의 재구성 도감에 기록합니다.\nOFF: 이 전투에서는 새 도감 기록을 남기지 않습니다. 기존 도감과 실제 흡수 효과는 유지됩니다.")]
    public bool saveAbsorbedPiecesToCatalog = true;

    [Header("Enemy Formation")]
    // <변경부분> 이 스테이지에서 사용할 적 기물 편성 데이터
    // 기물 10개를 StageBattleData에 직접 넣지 않고, PieceFormationData로 분리해서 재사용한다.
    public PieceFormationData enemyFormationData;

    [Header("Battle Reward")]
    // <변경부분> 이 스테이지 전투 승리 후 사용할 보상 데이터
    // 여러 StageBattleData가 같은 BattleRewardData를 공유할 수 있다.
    public BattleRewardData battleRewardData;

    [Header("Battle Win Scene")]

    // <변경부분> 이 스테이지에서 승리하고
    // 보상 팝업 확인까지 끝낸 뒤 이동할 Scene 이름.
    //
    // 일반 전투:
    // WorldMapScene
    //
    // 컷씬:
    // TextCutsceneScene
    //
    // 최종 보스:
    // Title Scene 등
    //
    // 비어 있는 경우에는 BattleEndFlowController의
    // 기존 WorldMap Scene 설정을 fallback으로 사용한다.
    public string victorySceneName =
    "WorldMapScene";

    // <변경부분> 승리 후 TextCutsceneScene으로 이동할 경우
    // 다음 컷씬에서 실행할 TextCutsceneData.
    //
    // null:
    // 별도의 컷씬 데이터를 전달하지 않는다.
    //
    // Data 지정:
    // 보상 팝업 확인 후 Scene을 이동하기 직전에
    // TextCutsceneRuntimeState에 Pending Data로 등록한다.
    //
    // 실제 컷씬 재생 Scene 이름은
    // victorySceneName에 별도로 지정한다.
    public TextCutsceneData victoryCutsceneData;
    [InspectorName("월드맵 이벤트 데이터 (선택)")] public WorldMapEventData victoryWorldMapEventData;

    [Header("Enemy AI")]
    // Enemy AI가 Enemy 턴 시작 시
    // 고유스킬 후보를 고려할지 결정하는 확률.
    //
    // 이 확률은 Enemy 턴 시작 순간 한 번만 판정하며,
    // 같은 Enemy 턴 안에서 고유스킬 사용 후 재평가하거나
    // ChanceAttack 추가 행동이 발생해도 다시 추첨하지 않는다.
    //
    // 0%:
    // 해당 스테이지의 Enemy AI는 고유스킬을 고려하지 않는다.
    //
    // 100%:
    // 사용 가능한 고유스킬 후보를 항상 전술 평가에 포함한다.
    //
    // 실제 어떤 고유스킬을 사용할지는
    // BattleAIActionEvaluator의 전술 점수로 결정하며,
    // Evaluator에서는 별도의 고유스킬 사용 확률을 다시 적용하지 않는다.
    [Range(0f, 100f)]
    public float enemyUniqueSkillUseChance =
    100f;

    // <변경부분> Enemy AI가 한 번의 Enemy 턴 동안
    // 실제로 성공시킬 수 있는 고유 능력(Ability)의 최대 사용 횟수.
    // 0: 해당 스테이지에서는 AI가 능력을 사용하지 않는다.
    // 1 이상: 확률 판정에 성공한 턴에 지정 횟수까지 사용한다.
    // 이동/공격 및 ChanceAttack 추가 행동은 이 횟수에 포함하지 않는다.
    // 플레이어 능력 사용 횟수와 개별 능력 쿨타임에는 영향을 주지 않는다.
    [Min(0)]
    public int enemyMaxUniqueSkillUsesPerTurn = 1;

    [Header("Enemy General Skill Grant Rules")]
    // <변경부분> 스테이지 시작 시 적 기물에게 랜덤으로 부여할 일반스킬 규칙 목록
    // BattleSetupManager가 이 배열을 읽어서 Enemy 기물에게만 적용한다.
    public EnemyGeneralSkillGrantRule[] enemyGeneralSkillGrantRules;

    // StageBattleData 자체만 검사할 때 사용하는 기본 Validation.
    //
    // Runtime RunState가 존재한다고 가정하지 않기 때문에
    // playerFormationData까지 정상적으로 연결되어 있어야 유효한 것으로 판단한다.
    //
    // Editor 검사나 Runtime Context가 없는 외부 검사에서도
    // 기존 IsValid() 호출 방식을 그대로 유지할 수 있다.
    public bool IsValid()
    {
        return IsValid(
            false
        );
    }


    // 현재 전투 진입 상황까지 고려하여
    // StageBattleData가 실제 Battle Setup에 사용 가능한지 검사한다.
    //
    // hasRunStatePlayerPieces:
    // 현재 RunStateManager에 실제로 사용할 수 있는
    // Player 기물 데이터가 존재하는지를 BattleSetupManager가 전달한다.
    //
    // StageBattleData는 RunStateManager를 직접 참조하지 않고
    // 전투 데이터 자체의 Validation 규칙만 담당한다.
    public bool IsValid(
        bool hasRunStatePlayerPieces)
    {
        // 모든 전투 스테이지는
        // 사용할 BackgroundMapData가 반드시 필요하다.
        if (backgroundMapData == null)
        {
            return false;
        }

        // 저장된 Player RunState를 사용할 수 있는지는
        // Stage 설정과 실제 Runtime 데이터가 모두 만족해야 한다.
        bool canUseRunStatePlayerPieces =
            useRunStatePlayerPieces &&
            hasRunStatePlayerPieces;

        // 실제 사용할 RunState 기물이 없다면
        // Stage의 기본 Player Formation이 반드시 필요하다.
        if (canUseRunStatePlayerPieces == false)
        {
            if (playerFormationData == null)
            {
                return false;
            }

            if (playerFormationData.IsValid() == false)
            {
                return false;
            }
        }

        // Enemy Formation은 RunState와 관계없이
        // 모든 전투에서 반드시 필요하다.
        if (enemyFormationData == null)
        {
            return false;
        }

        if (enemyFormationData.IsValid() == false)
        {
            return false;
        }


        // <변경부분>
        // 보스 전투로 설정된 스테이지에서만
        // 연결된 BossBattleData를 추가 검사한다.
        //
        // 일반 전투 및 기존 튜토리얼의
        // Validation 방식에는 영향을 주지 않는다.

        if (IsBossBattle)
        {
            if (bossBattleData.IsValid() == false)
            {
                return false;
            }
        }

        return true;
    }
}