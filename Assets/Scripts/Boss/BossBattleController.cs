using UnityEngine;

// <변경부분>
// 보스 전투의 전체 런타임 상태를 관리하는 컨트롤러.
//
// BossBattleData는 변경되지 않는 설정 원본으로 사용하며,
// 현재 HP, 보스 인스턴스, 전투 진행 상태 등은
// 이 컨트롤러에서 별도로 관리한다.
//
// 실제 이동 및 애니메이션은 기존 보스 Visual의
// 전용 컨트롤러에 요청한다.

[DisallowMultipleComponent]
public class BossBattleController : MonoBehaviour
{
    // =====================================================
    // References
    // =====================================================

    [Header("References")]

    // 실제 보스 Prefab이 생성될 부모 Transform.
    //
    // BattleScene에서는 WorldRoot 또는
    // 보스 전용 Visual Root를 연결한다.

    [SerializeField]
    private Transform bossVisualRoot;


    // <변경부분>
    // 동적으로 생성되는 보스에게 전달할
    // Scene의 공용 타일 충격파 Controller.

    [SerializeField]
    private BattleTileImpactWave tileImpactWave;


    // <변경부분>
    // 실제 배틀 보드와 보스의 논리 점유 영역을 연결한다.

    [SerializeField]
    private BoardManager boardManager;


    // <변경부분>
    // Slam 착지 시 기물 Capture 및
    // 기존 전투 사망 처리에 사용한다.

    [SerializeField]
    private BattleManager battleManager;


    // =====================================================
    // Boss Summon
    // =====================================================

    [Header("Boss Summon")]

    [SerializeField, InspectorName("보스 소환 데이터")]
    private BossSummonData summonData;


    // =====================================================
    // Boss Slam Capture
    // =====================================================

    [Header("Boss Slam Capture")]

    // 촬영 또는 연출 테스트 시
    // 실제 기물 제거를 비활성화할 수 있다.

    [SerializeField]
    private bool enableSlamCapture = true;

    // <변경부분> 일반 이동 착지 캡처 활성화
    [SerializeField, InspectorName("일반 이동 착지 캡처")]
    private bool enableMoveCapture = true;

    // <변경부분> 슬램 밀어내기 방향
    [SerializeField, InspectorName("슬램 밀어내기 방향")]
    private SlamPushDirection pushDirection =
        SlamPushDirection.SE;

    // <변경부분> 슬램 밀어내기 대상
    [SerializeField, InspectorName("슬램 밀어내기 대상")]
    private SlamPushTarget pushTarget =
        SlamPushTarget.Both;


    // <변경부분>
    // 배틀 보드 외부 Slam 착지 시에도
    // 기존 밀어내기 방향 및 대상 설정을 적용한다.

    [SerializeField, InspectorName("배경 타일 슬램 밀어내기")]
    [Tooltip("보드 외부에 슬램으로 착지해도 지정된 진영의 기물을 밀어냅니다.")]
    private bool enableBackgroundSlamPush = false;


    // =====================================================
    // Boss Test
    // =====================================================

    [Header("Boss Test")]

    // 실제 BattleSetupManager 연결 전에도
    // StageBattleData를 사용해 보스 생성 테스트가 가능하다.

    [SerializeField]
    private StageBattleData testStageData;


    // 테스트 시 보스가 생성될 지면 위치.

    [SerializeField]
    private Transform testSpawnPoint;


    // =====================================================
    // Boss Occupancy Test
    // =====================================================

    [Header("Boss Occupancy Test")]

    // <변경부분>
    // 점유 상태를 조회할 배틀 타일 좌표.

    [SerializeField]
    private Vector2Int testOccupancyTile =
        new Vector2Int(2, 4);

    // Scene View 점유 타일 표시 여부.

    [SerializeField]
    private bool showOccupancyGizmos = true;

    [SerializeField]
    private Color occupancyGizmoColor =
        new Color(1f, 0.25f, 0.15f, 0.85f);


    // =====================================================
    // Runtime
    // =====================================================

    // <변경부분>
    // 현재 스테이지에서 등장할 예정인 보스 데이터.
    //
    // 데이터 준비 단계에서는 실제 보스 Prefab을
    // 생성하지 않는다.

    private BossBattleData preparedBossData;


    // 실제 생성되어 전투에 참여 중인 보스 데이터.

    private BossBattleData activeBossData;

    private GameObject bossInstance;

    private BossMovementController movementController;

    private BossSlamController slamController;

    private BossSpineAnimationController animationController;

    private int maxHP;

    private int currentHP;


    // <변경부분>
    // 현재 보스의 논리 점유 영역.
    //
    // 일반 기물을 관리하는 PieceManager와 독립적으로 관리한다.

    private readonly BossBoardOccupancy bossOccupancy =
        new BossBoardOccupancy();


    // <변경부분>
    // 도약 시점에 계산해 둔 착지 예정 영역.
    //
    // Wave 진행 중에는 실제 타일 Transform이 움직이므로
    // 도약 Wave 실행 전에 목적지 영역을 계산한다.

    private RectInt pendingLandingArea;

    private bool hasPendingLandingArea;

    private bool pendingLandingNeedsRefresh;


    // <변경부분>
    // 보드 외부 보스의 렌더링 전용 영역.
    // 실제 타일 점유 및 Capture에는 사용하지 않는다.

    private RectInt? outsideSortingArea;

    internal RectInt? VisualLandingArea =>
        hasPendingLandingArea
            ? (RectInt?)pendingLandingArea
            : outsideSortingArea;


    // =====================================================
    // Runtime Properties
    // =====================================================

    // <변경부분>
    // 실제 등장하기 전에 준비된 보스 데이터.

    public BossBattleData PreparedBossData =>
        preparedBossData;

    public bool IsBossPrepared =>
        preparedBossData != null;


    public BossBattleData ActiveBossData =>
        activeBossData;

    public GameObject BossInstance =>
        bossInstance;

    public BossMovementController MovementController =>
        movementController;

    public BossSlamController SlamController =>
        slamController;

    public BossSpineAnimationController AnimationController =>
        animationController;

    public int MaxHP =>
        maxHP;

    public int CurrentHP =>
        currentHP;

    public bool IsInitialized =>
        bossInstance != null;


    // =====================================================
    // Boss Summon
    // =====================================================

    // =====================================================
    // Attack Chance Settings
    // =====================================================

    [Header("Attack Chance Settings")]

    [SerializeField, Min(1)]
    private int attackChanceTurns = 3;

    [SerializeField]
    private bool playAttackChanceEnd = true;

    [SerializeField, Min(0.01f)]
    private float attackChanceEndPlaybackSpeed = 1f;

    [SerializeField, Min(0f)]
    private float attackChanceMoveMix = 0.05f;


    [Header("Attack Chance Return")]

    [SerializeField]
    private Transform attackChanceReturnPoint;


    [Header("Attack Chance Runtime")]

    [SerializeField]
    private int remainingAttackChanceTurns;


    // <변경부분>
    // 확대 / 축소에 대응하기 위해
    // Boss Visual Root 기준 로컬 좌표로 저장한다.

    private Vector3 initialBossGroundLocal;


    // =====================================================
    // 보스 연출 중 카메라 Zoom 잠금
    // =====================================================

    internal bool BlocksManualZoom =>
        IsInitialized &&
        (
            (movementController != null &&
             movementController.IsMoving) ||

            pendingLandingNeedsRefresh ||

            (tileImpactWave != null &&
             tileImpactWave.IsPlaying)
        );

    private bool isAttackChanceActive;

    private bool isAttackChanceReturning;

    private bool attackChanceTakeoffHandled;


    public bool IsAttackChanceActive =>
        isAttackChanceActive;

    public bool IsAttackChanceReturning =>
        isAttackChanceReturning;

    public int RemainingAttackChanceTurns =>
        remainingAttackChanceTurns;


    public bool TrySummonPieces()
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !IsInitialized ||
            battleManager == null ||
            summonData == null ||
            movementController == null ||
            movementController.IsMoving ||
            pendingLandingNeedsRefresh ||
            (tileImpactWave != null &&
             tileImpactWave.IsPlaying))
        {
            Debug.LogWarning(
                "[BossSummon] 보스 상태 또는 소환 데이터를 확인하세요.",
                this
            );

            return false;
        }

        return battleManager.TrySummonBossPieces(
            this,
            summonData
        );
    }

    // =====================================================
    // Attack Chance 시작
    // =====================================================

    [ContextMenu("Boss Test/Start Attack Chance")]
    private void TestStartAttackChance()
    {
        TryStartAttackChance();
    }


    public bool TryStartAttackChance()
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !IsInitialized ||
            isAttackChanceActive ||
            isAttackChanceReturning ||
            battleManager == null ||
            movementController == null ||
            movementController.IsMoving ||
            animationController == null ||
            !animationController.isActiveAndEnabled ||
            !HasBoardOccupancy ||
            pendingLandingNeedsRefresh ||
            (tileImpactWave != null &&
             tileImpactWave.IsPlaying))
        {
            Debug.LogWarning(
                "[AttackChance] 현재 시작할 수 없는 상태입니다.",
                this
            );

            return false;
        }


        // 필수 애니메이션 확인

        if (!animationController.HasAnimation(
                BossAnimationKey.AttackChanceStart) ||
            !animationController.HasAnimation(
                BossAnimationKey.AttackChanceIdle) ||
            !animationController.HasAnimation(
                BossAnimationKey.MoveStart) ||
            !animationController.HasAnimation(
                BossAnimationKey.MoveEnd))
        {
            Debug.LogWarning(
                "[AttackChance] 필수 애니메이션이 없습니다.",
                this
            );

            return false;
        }

        if (playAttackChanceEnd &&
            !animationController.HasAnimation(
                BossAnimationKey.AttackChanceEnd))
        {
            Debug.LogWarning(
                "[AttackChance] Attack Chance End가 없습니다.",
                this
            );

            return false;
        }


        // 복귀 위치 검증

        Vector3 destination =
            GetAttackChanceReturnPosition();

        if (boardManager == null ||
            activeBossData == null ||
            !BossBoardPositionUtility.TryResolveWorldArea(
                boardManager,
                destination,
                activeBossData.occupancySize,
                out RectInt returnArea))
        {
            Debug.LogWarning(
                "[AttackChance] 복귀 위치를 계산할 수 없습니다.",
                this
            );

            return false;
        }

        RectInt battleArea = new RectInt(
            0,
            0,
            boardManager.Width,
            boardManager.Height
        );

        if (battleArea.Overlaps(returnArea))
        {
            Debug.LogWarning(
                "[AttackChance] 복귀 위치가 배틀 보드와 겹칩니다.",
                this
            );

            return false;
        }


        if (!battleManager.TryBeginBossAttackChance(this))
        {
            return false;
        }

        remainingAttackChanceTurns =
            Mathf.Max(1, attackChanceTurns);

        isAttackChanceActive = true;

        isAttackChanceReturning = false;

        attackChanceTakeoffHandled = false;

        StartCoroutine(
            PlayAttackChanceStartRoutine()
        );

        return true;
    }


    private Vector3 GetAttackChanceReturnPosition()
    {
        // 직접 지정한 복귀 위치 우선 사용

        if (attackChanceReturnPoint != null)
        {
            return attackChanceReturnPoint.position;
        }


        // <변경부분>
        // 현재 확대 / 축소 배율이 적용된
        // 실제 복귀 월드 좌표를 다시 계산한다.

        return bossVisualRoot.TransformPoint(
            initialBossGroundLocal
        );
    }


    private System.Collections.IEnumerator
        PlayAttackChanceStartRoutine()
    {
        yield return animationController.PlayOnceRoutine(
            BossAnimationKey.AttackChanceStart,
            BossAnimationKey.AttackChanceIdle
        ); battleManager.CancelBossAttackChance(this);

        if (!IsInitialized ||
            !isAttackChanceActive ||
            battleManager == null)
        {
            yield break;
        }

        battleManager.FinishBossAttackChanceStart(this);

        Debug.Log(
            $"[AttackChance] 시작 완료 | " +
            $"남은 턴: {remainingAttackChanceTurns}",
            this
        );
    }


    // =====================================================
    // 플레이어 턴 종료 시 카운트 감소
    // =====================================================

    internal bool ConsumeAttackChanceTurn()
    {
        if (!isAttackChanceActive ||
            isAttackChanceReturning ||
            !IsInitialized)
        {
            return false;
        }

        remainingAttackChanceTurns =
            Mathf.Max(
                0,
                remainingAttackChanceTurns - 1
            );

        Debug.Log(
            $"[AttackChance] 남은 턴: " +
            $"{remainingAttackChanceTurns}",
            this
        );

        return remainingAttackChanceTurns == 0;
    }


    // =====================================================
    // Attack Chance End → Move Start
    // =====================================================

    internal System.Collections.IEnumerator
        PlayAttackChanceReturnRoutine()
    {
        isAttackChanceReturning = true;

        attackChanceTakeoffHandled = false;


        // Attack Chance End 실행
        // 일반 Idle을 중간에 재생하지 않는다.

        if (playAttackChanceEnd)
        {
            System.Collections.IEnumerator endRoutine =
                animationController.PlayOnceRoutine(
                    BossAnimationKey.AttackChanceEnd
                );

            bool speedApplied = false;

            while (endRoutine.MoveNext())
            {
                if (!IsInitialized ||
                    !isAttackChanceActive)
                {
                    yield break;
                }

                if (!speedApplied)
                {
                    var skeleton =
                        animationController.SkeletonAnimation;

                    if (skeleton != null &&
                        skeleton.AnimationState != null)
                    {
                        var track =
                            skeleton.AnimationState.GetTrack(0);

                        if (track != null)
                        {
                            track.TimeScale =
                                Mathf.Max(
                                    0.01f,
                                    attackChanceEndPlaybackSpeed
                                );

                            speedApplied = true;
                        }
                    }
                }

                yield return endRoutine.Current;
            }
        }


        if (!IsInitialized ||
            !isAttackChanceActive ||
            movementController == null ||
            animationController == null)
        {
            yield break;
        }


        // End 마지막 자세에서 즉시 Move Start로 전환

        Vector3 destination =
            GetAttackChanceReturnPosition();

        if (!movementController.TryMoveTo(destination))
        {
            Debug.LogWarning(
                "[AttackChance] 배경 복귀 이동 실패",
                this
            );

            animationController.PlayIdle();

            ResetAttackChanceState();

            yield break;
        }


        // End → Move Start 연결 보간

        var moveSkeleton =
            animationController.SkeletonAnimation;

        if (moveSkeleton != null &&
            moveSkeleton.AnimationState != null)
        {
            var moveTrack =
                moveSkeleton.AnimationState.GetTrack(0);

            if (moveTrack != null)
            {
                moveTrack.MixDuration =
                    Mathf.Max(
                        0f,
                        attackChanceMoveMix
                    );
            }
        }


        while (IsInitialized &&
               movementController != null &&
               movementController.IsMoving)
        {
            yield return null;
        }


        if (IsInitialized)
        {
            Debug.Log(
                "[AttackChance] 배경 복귀 완료",
                this
            );
        }

        ResetAttackChanceState();
    }


    internal void ResetAttackChanceState()
    {
        remainingAttackChanceTurns = 0;

        isAttackChanceActive = false;

        isAttackChanceReturning = false;

        attackChanceTakeoffHandled = false;
    }


    [ContextMenu("Boss Summon/소환 테스트")]
    private void TestBossSummon()
    {
        if (battleManager == null ||
            !battleManager.CanUseManualCameraDrag ||
            (battleManager.CurrentTurn != BattleTurn.Player &&
             !battleManager.IsPlayerDeploymentPhase))
        {
            Debug.LogWarning(
                "[BossSummon] 플레이어 대기 상태에서 테스트하세요.",
                this
            );

            return;
        }

        TrySummonPieces();
    }


    [ContextMenu("Boss Summon/생존 기물 확인")]
    private void CheckBossSummonedPieces()
    {
        if (battleManager == null)
        {
            return;
        }

        Debug.Log(
            $"[BossSummon] 남은 소환 기물 수: " +
            $"{battleManager.GetAliveBossSummonCount()}",
            this
        );
    }


    // =====================================================
    // Boss Occupancy Properties
    // =====================================================

    // <변경부분>
    // 현재 보스가 배틀 보드에 등록되어 있는지 확인한다.

    public bool HasBoardOccupancy =>
        IsInitialized &&
        bossOccupancy.HasOccupancy &&
        bossOccupancy.Owner == bossInstance;

    public RectInt OccupiedArea =>
        HasBoardOccupancy
            ? bossOccupancy.OccupiedArea
            : default;

    public int OccupiedTileCount =>
        HasBoardOccupancy
            ? bossOccupancy.OccupiedTileCount
            : 0;


    // =====================================================
    // Boss Stage Preparation
    // =====================================================

    // <변경부분>
    // BattleSetupManager에서 현재 StageBattleData를 전달한다.
    //
    // 일반 전투:
    // 보스 데이터를 준비하지 않고 정상 종료한다.
    //
    // 보스 전투:
    // BossBattleData를 검사하고 등장할 데이터를 준비한다.
    //
    // 이 단계에서는 보스 Prefab을 생성하지 않는다.

    public bool TryPrepareStage(
        StageBattleData stageData)
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled)
        {
            return false;
        }

        // 이미 보스가 생성된 전투에서는
        // 준비 데이터를 임의로 변경하지 않는다.

        if (IsInitialized)
        {
            Debug.LogWarning(
                "[BossBattle] 이미 보스가 생성되어 있습니다.",
                this
            );

            return false;
        }

        // 이전 스테이지에서 준비한 데이터가
        // 남아 있지 않도록 초기화한다.

        preparedBossData = null;

        if (stageData == null)
        {
            Debug.LogWarning(
                "[BossBattle] StageBattleData가 없습니다.",
                this
            );

            return false;
        }


        // 일반 전투에서는 보스를 준비하지 않는다.

        if (!stageData.IsBossBattle)
        {
            return true;
        }


        // 보스 전투 데이터 검사.

        BossBattleData data =
            stageData.bossBattleData;

        if (!data.IsValid(out string errorMessage))
        {
            Debug.LogError(
                $"[BossBattle] 보스 데이터 준비 실패: " +
                $"{errorMessage}",
                this
            );

            return false;
        }


        preparedBossData = data;


        Debug.Log(
            $"[BossBattle] 보스 데이터 준비 완료 | " +
            $"Stage: {stageData.stageName} | " +
            $"Boss ID: {preparedBossData.bossId}",
            this
        );

        return true;
    }


    // =====================================================
    // Boss Spawn Request
    // =====================================================

    // <변경부분>
    // 준비된 보스를 지정한 월드 좌표에 생성한다.
    //
    // 이후 Battle Event의 보스 등장 Step에서
    // 이 함수를 호출할 수 있다.
    //
    // 기존 TryInitialize를 재사용하므로
    // 보스 생성 및 HP 초기화 방식은 변경하지 않는다.

    public bool TrySpawnPreparedBoss(
        Vector3 spawnPosition)
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled)
        {
            return false;
        }

        if (!IsBossPrepared)
        {
            Debug.LogWarning(
                "[BossBattle] 준비된 보스 데이터가 없습니다.",
                this
            );

            return false;
        }

        return TryInitialize(
            preparedBossData,
            spawnPosition
        );
    }


    // =====================================================
    // Boss Initialization
    // =====================================================

    // <변경부분>
    // 전달받은 BossBattleData를 기준으로
    // 실제 보스 인스턴스를 생성하고 초기화한다.
    //
    // spawnPosition은 보스 Movement Root의
    // 실제 지면 월드 좌표를 의미한다.

    public bool TryInitialize(
        BossBattleData data,
        Vector3 spawnPosition)
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled)
        {
            return false;
        }

        // 동일한 전투에서 보스가 중복 생성되지 않도록 한다.

        if (IsInitialized)
        {
            Debug.LogWarning(
                "[BossBattle] 이미 보스가 생성되어 있습니다.",
                this
            );

            return false;
        }

        if (data == null)
        {
            Debug.LogWarning(
                "[BossBattle] BossBattleData가 없습니다.",
                this
            );

            return false;
        }

        if (!data.IsValid(out string errorMessage))
        {
            Debug.LogWarning(
                $"[BossBattle] 데이터 초기화 실패: {errorMessage}",
                this
            );

            return false;
        }

        if (bossVisualRoot == null ||
            !bossVisualRoot.gameObject.activeInHierarchy)
        {
            Debug.LogWarning(
                "[BossBattle] 활성화된 Boss Visual Root가 필요합니다.",
                this
            );

            return false;
        }


        // -------------------------------------------------
        // 보스 Prefab 생성
        // -------------------------------------------------

        // 기존 Prefab의 로컬 Scale 및 Rotation을 유지한다.

        bossInstance =
            Instantiate(
                data.bossPrefab,
                bossVisualRoot,
                false
            );


        // -------------------------------------------------
        // 보스 Visual 참조
        // -------------------------------------------------

        movementController =
            bossInstance.GetComponent<
                BossMovementController
            >();

        slamController =
            bossInstance.GetComponent<
                BossSlamController
            >();

        animationController =
            movementController != null
                ? movementController.AnimationController
                : null;


        // 필수 Visual 참조가 정상적으로 초기화되었는지 검사한다.

        if (movementController == null ||
            !movementController.isActiveAndEnabled ||
            movementController.MovementRoot == null ||
            !movementController.MovementRoot.gameObject.activeInHierarchy ||
            animationController == null ||
            !animationController.isActiveAndEnabled)
        {
            Debug.LogError(
                "[BossBattle] 보스 Visual 참조 초기화에 실패했습니다.",
                this
            );

            ClearBoss();

            return false;
        }


        // -------------------------------------------------
        // 보스 초기 위치 설정
        // -------------------------------------------------

        // Prefab Root와 Movement Root의 위치가 다르더라도
        // 실제 지면 Root가 지정한 월드 좌표에 위치하도록 한다.

        Vector3 positionOffset =
            spawnPosition -
            movementController.MovementRoot.position;

        bossInstance.transform.position +=
            positionOffset;

        // <변경부분>
        // 최초 보스 생성 위치를 배경 복귀 위치로 저장한다.

        initialBossGroundLocal =
            bossVisualRoot.InverseTransformPoint(
                movementController.MovementRoot.position
            );


        // <변경부분>
        // 카메라 확대 / 축소 잠금 판정 대상 등록

        if (battleManager != null)
        {
            battleManager.ZoomBoss = this;
        }

        remainingAttackChanceTurns = 0;

        isAttackChanceActive = false;
        isAttackChanceReturning = false;
        attackChanceTakeoffHandled = false;




        // -------------------------------------------------
        // 런타임 데이터 초기화
        // -------------------------------------------------

        // <변경부분>
        // 이전 보스의 논리 점유 정보가 남아 있지 않도록 한다.

        bossOccupancy.Clear();

        activeBossData = data;

        maxHP =
            data.maxHP;

        currentHP =
            maxHP;


        // <변경부분>
        // 실제 보스 데이터의 점유 크기와
        // Scene 충격파 Controller를 일반 이동에 전달한다.

        if (movementController != null)
        {
            movementController.ConfigureTileImpactWave(
                tileImpactWave,
                data.occupancySize
            );

            // <변경부분>
            // 현재 보스를 관리하는 전투 컨트롤러를 전달한다.

            movementController.ConfigureBossBattleController(
                this
            );
        }


        // <변경부분>
        // 실제 생성된 보스의 지면 위치를 기준으로
        // 최초 논리 점유를 등록한다.
        //
        // 배경에 생성된 보스는 점유 없이 유지한다.

        ResetPendingLandingArea();

        if (boardManager != null)
        {
            RefreshAutomaticBossOccupancy();
        }
        else
        {
            Debug.LogWarning(
                "[BossOccupancy] BoardManager가 연결되지 않아 " +
                "자동 점유를 사용할 수 없습니다.",
                this
            );
        }


        // <변경부분>
        // 실제 보스 데이터의 점유 크기와
        // Scene 충격파 Controller를 Slam에 전달한다.

        if (slamController != null)
        {
            slamController.ConfigureTileImpactWave(
                tileImpactWave,
                data.occupancySize
            );
        }


        // -------------------------------------------------
        // 기본 애니메이션
        // -------------------------------------------------

        animationController.PlayIdle();


        Debug.Log(
            $"[BossBattle] 보스 초기화 완료 | " +
            $"ID: {data.bossId} | " +
            $"HP: {currentHP}/{maxHP} | " +
            $"Size: {data.occupancySize}",
            this
        );

        return true;
    }


    // =====================================================
    // Boss Board Occupancy
    // =====================================================

    // <변경부분>
    // 전달받은 보스 점유 영역을 등록한다.
    //
    // 이후 실제 Slam Impact 판정에서도
    // 이미 계산된 점유 영역을 전달할 수 있다.

    public bool TryRegisterBossOccupancy(
        RectInt occupiedArea)
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !IsInitialized ||
            activeBossData == null ||
            boardManager == null)
        {
            return false;
        }

        Vector2Int expectedSize =
            activeBossData.occupancySize;

        // 실제 보스 데이터의 점유 크기와 일치해야 한다.

        if (occupiedArea.width != expectedSize.x ||
            occupiedArea.height != expectedSize.y)
        {
            Debug.LogWarning(
                "[BossOccupancy] 보스 점유 크기가 일치하지 않습니다.",
                this
            );

            return false;
        }

        if (!bossOccupancy.TryRegister(
                boardManager,
                bossInstance,
                occupiedArea))
        {
            Debug.LogWarning(
                $"[BossOccupancy] 점유 영역 등록 실패 | " +
                $"Area: {occupiedArea}",
                this
            );

            return false;
        }

        Debug.Log(
            $"[BossOccupancy] 점유 등록 완료 | " +
            $"Boss: {activeBossData.bossId} | " +
            $"Area: {OccupiedArea} | " +
            $"Tiles: {OccupiedTileCount}",
            this
        );

        return true;
    }


    // <변경부분>
    // 현재 보스의 실제 지면 월드 위치를 기준으로
    // 점유 영역을 계산하여 등록한다.
    //
    // 실제 타일 위치가 안정된 상태에서만 사용한다.

    public bool TryRegisterCurrentBossOccupancy()
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !IsInitialized ||
            activeBossData == null ||
            movementController == null ||
            movementController.MovementRoot == null ||
            boardManager == null)
        {
            Debug.LogWarning(
                "[BossOccupancy] 보스 또는 BoardManager 참조를 확인하세요.",
                this
            );

            return false;
        }

        // 일반 이동 및 Slam 도중 등록 차단.

        if (movementController.IsMoving)
        {
            Debug.LogWarning(
                "[BossOccupancy] 보스 이동 중에는 등록할 수 없습니다.",
                this
            );

            return false;
        }

        // 타일 반동 중 실제 위치를 사용하면
        // 잘못된 격자 좌표가 계산될 수 있다.

        if (tileImpactWave != null &&
            tileImpactWave.IsPlaying)
        {
            Debug.LogWarning(
                "[BossOccupancy] Wave 종료 후 등록하세요.",
                this
            );

            return false;
        }

        Vector3 worldPosition =
            movementController.MovementRoot.position;

        if (!BossBoardPositionUtility.TryResolveWorldArea(
                boardManager,
                worldPosition,
                activeBossData.occupancySize,
                out RectInt occupiedArea))
        {
            Debug.LogWarning(
                "[BossOccupancy] 월드 좌표 변환 실패",
                this
            );

            return false;
        }

        return TryRegisterBossOccupancy(
            occupiedArea
        );
    }


    // <변경부분>
    // 지정한 타일을 보스가 점유 중인지 조회한다.

    public bool IsBossOccupied(
        Vector2Int gridPosition)
    {
        return
            HasBoardOccupancy &&
            bossOccupancy.Contains(
                gridPosition
            );
    }


    // <변경부분>
    // 지정한 타일을 점유하는 보스 인스턴스를 반환한다.

    public bool TryGetBossAt(
        Vector2Int gridPosition,
        out GameObject foundBoss)
    {
        foundBoss = null;

        if (!HasBoardOccupancy)
        {
            return false;
        }

        return bossOccupancy.TryGetBossAt(
            gridPosition,
            out foundBoss
        );
    }


    // <변경부분>
    // 보스 인스턴스와 HP는 유지하면서
    // 배틀 보드 점유 정보만 해제한다.

    public void ClearBossOccupancy()
    {
        // <변경부분>
        // 이전 보드 외부 정렬 정보 초기화

        outsideSortingArea = null;

        bossOccupancy.Clear();

        // <변경부분>
        // 수동 해제 및 보스 제거 시
        // 이전 착지 예정 정보도 함께 초기화한다.

        ResetPendingLandingArea();
    }


    // =====================================================
    // Boss Automatic Occupancy
    // =====================================================

    // <변경부분>
    // 이전 이동의 착지 예정 정보를 초기화한다.

    private void ResetPendingLandingArea()
    {
        pendingLandingArea = default;

        hasPendingLandingArea = false;

        pendingLandingNeedsRefresh = false;
    }


    // <변경부분>
    // 전체 보스 영역이 보드 내부에 있는지 검사한다.
    //
    // 일부만 걸쳐 있거나 완전히 외부에 있는 경우
    // 논리 점유를 등록하지 않는다.

    private bool IsBossAreaInsideBoard(
    RectInt area)
    {
        return
            boardManager != null &&
            area.width > 0 &&
            area.height > 0 &&
            area.width <= boardManager.Width &&
            area.height <= boardManager.Height &&
            area.xMin >= 0 &&
            area.yMin >= 0 &&
            area.xMin <= boardManager.Width - area.width &&
            area.yMin <= boardManager.Height - area.height;
    }


    // =====================================================
    // Move Sorting Preview
    // =====================================================

    // <변경부분>
    // 일반 Move 시작부터 실제 착지 직전까지
    // 렌더링 전용 착지 예정 영역을 제공한다.
    //
    // 실제 보스 점유 정보는 변경하지 않는다.

    internal bool TryGetMoveSortingArea(
        out RectInt area)
    {
        area = default;

        if (movementController == null ||
            activeBossData == null ||
            boardManager == null)
        {
            return false;
        }

        Vector3? target =
            movementController.MoveSortingTarget;

        if (!target.HasValue)
        {
            return false;
        }

        // 이륙 이후에는 기존에 계산된
        // 착지 예정 영역을 우선 사용한다.
        //
        // Wave로 움직이는 타일의 영향을 방지한다.
        if (hasPendingLandingArea)
        {
            area = pendingLandingArea;
        }

        // Move Start 애니메이션이 시작되었지만
        // 아직 실제 이륙하지 않은 경우
        // 목적지 월드 좌표를 사용한다.
        else if ((tileImpactWave != null &&
                  tileImpactWave.IsPlaying) ||
                 !BossBoardPositionUtility.TryResolveWorldArea(
                     boardManager,
                     target.Value,
                     activeBossData.occupancySize,
                     out area))
        {
            return false;
        }

        // 보드 내부에 완전히 들어오는 영역만 허용한다.
        return IsBossAreaInsideBoard(area);
    }


    // <변경부분>
    // 실제 점유 영역 적용.
    //
    // 보드 외부 착지 시 기존 점유를 해제한다.

    private bool ApplyBossLandingArea(
       RectInt area)
    {
        // <변경부분>
        // 새로운 착지 위치를 기준으로 정렬 정보 갱신

        outsideSortingArea = null;

        if (!IsBossAreaInsideBoard(area))
        {
            // 논리 점유는 해제하되
            // 렌더링용 영역은 유지한다.

            outsideSortingArea = area;

            bossOccupancy.Clear();

            Debug.Log(
                $"[BossOccupancy] 보드 외부 위치 | " +
                $"Area: {area} | 점유 없음",
                this
            );

            return true;
        }

        if (!TryRegisterBossOccupancy(area))
        {
            // 새로운 위치 등록 실패 시
            // 이전 위치의 점유가 남지 않도록 정리한다.

            bossOccupancy.Clear();

            return false;
        }

        return true;
    }


    // <변경부분>
    // 현재 보스의 실제 지면 위치에서
    // 논리 점유 정보를 다시 계산한다.
    //
    // 타일 Wave가 진행 중일 경우
    // 안정된 위치가 될 때까지 계산을 보류한다.

    private void RefreshAutomaticBossOccupancy()
    {
        if (!IsInitialized ||
            activeBossData == null ||
            movementController == null ||
            movementController.MovementRoot == null ||
            boardManager == null)
        {
            return;
        }

        if (tileImpactWave != null &&
            tileImpactWave.IsPlaying)
        {
            pendingLandingNeedsRefresh = true;

            return;
        }

        pendingLandingNeedsRefresh = false;

        if (!BossBoardPositionUtility.TryResolveWorldArea(
                boardManager,
                movementController.MovementRoot.position,
                activeBossData.occupancySize,
                out RectInt area))
        {
            bossOccupancy.Clear();

            Debug.LogWarning(
                "[BossOccupancy] 현재 보스 위치 계산 실패",
                this
            );

            return;
        }

        ApplyBossLandingArea(area);
    }


    // =====================================================
    // Takeoff
    // =====================================================

    // <변경부분>
    // Move 및 Slam의 실제 도약 시점에 호출한다.
    //
    // 기존 점유를 해제하고
    // 새로운 착지 예정 영역을 계산한다.

    public void NotifyBossTakeoff(
        BossMovementController source,
        Vector3 targetPosition,
        RectInt? boardLandingArea = null)
    {
        if (!isActiveAndEnabled ||
            !IsInitialized ||
            source == null ||
            source != movementController ||
            activeBossData == null)
        {
            return;
        }

        ClearBossOccupancy();


        // <변경부분>
        // Attack Chance 종료 후 배경으로 복귀하는 순간.
        // 기존 보스 점유 영역이 해제된 직후 실행한다.

        if (isAttackChanceReturning &&
            !attackChanceTakeoffHandled &&
            !boardLandingArea.HasValue)
        {
            attackChanceTakeoffHandled = true;

            Debug.Log(
                "[AttackChance] Takeoff | 소환 연출 시작 지점",
                this
            );

            // 다음 작업
            // 보스 몸에서 구체 발사
            // 고정 / 랜덤 소환 위치 예약
            // 포물선 이동 및 순차 소환
        }


        // Board Slam은 이미 정확한 격자 영역을
        // 계산했으므로 해당 영역을 그대로 사용한다.

        if (boardLandingArea.HasValue)
        {
            pendingLandingArea =
                boardLandingArea.Value;

            hasPendingLandingArea = true;
        }
        else if (boardManager != null &&
                 (tileImpactWave == null ||
                  !tileImpactWave.IsPlaying))
        {
            // 일반 이동 및 자유 좌표 Slam.
            // 도약 Wave 실행 전에 목적지를 계산한다.

            hasPendingLandingArea =
                BossBoardPositionUtility.TryResolveWorldArea(
                    boardManager,
                    targetPosition,
                    activeBossData.occupancySize,
                    out pendingLandingArea
                );
        }

        Debug.Log(
            $"[BossOccupancy] Takeoff | " +
            $"기존 점유 해제 | " +
            $"Target: {targetPosition} | " +
            $"Area Ready: {hasPendingLandingArea}",
            this
        );
    }


    // =====================================================
    // Boss Landing / Capture
    // =====================================================

    // <변경부분> Slam 착지
    public void NotifyBossSlamLanding(
        BossMovementController source)
    {
        ResolveBossLanding(source, true);
    }

    // <변경부분> 일반 Move 착지
    public void NotifyBossLanding(
        BossMovementController source)
    {
        ResolveBossLanding(source, false);
    }

    // <변경부분> Move와 Slam의 공통 착지 처리
    private void ResolveBossLanding(
        BossMovementController source,
        bool isSlam)
    {
        if (!isActiveAndEnabled ||
            !IsInitialized ||
            source == null ||
            source != movementController ||
            activeBossData == null)
        {
            return;
        }

        // 이동 또는 슬램의 도약 시점에 준비된
        // 착지 예정 영역을 확인한다.

        bool hadPendingArea =
            hasPendingLandingArea;

        RectInt expectedArea =
            pendingLandingArea;

        // 실제 착지 위치의 점유 영역을 먼저 확정한다.

        CommitBossLanding(source);


        // <변경부분>
        // 배틀 보드 외부 Slam 밀어내기.
        //
        // 외부 착지는 논리 점유 및 Capture 없이
        // 기존 밀어내기 연출만 실행한다.
        //
        // 일반 Move에는 적용하지 않는다.

        if (isSlam &&
            hadPendingArea &&
            !IsBossAreaInsideBoard(expectedArea))
        {
            if (enableBackgroundSlamPush &&
                pushDirection != SlamPushDirection.Off &&
                battleManager != null &&
                battleManager.isActiveAndEnabled &&
                battleManager.IsBossBattleStage &&
                boardManager != null)
            {
                // 실제 점유 영역이 없으므로
                // 밀어내기 경로를 차단하지 않는다.
                //
                // <변경부분>
                // 방사형 밀어내기를 위해
                // 실제 보스 착지 영역을 별도로 전달한다.

                battleManager.BeginSlamPush(
                    new RectInt(0, 0, 0, 0),
                    pushDirection,
                    pushTarget,
                    expectedArea
                );
            }

            return;
        }


        // 이동 종류에 따라 캡처 활성화 여부를 결정한다.

        bool captureEnabled =
            isSlam
                ? enableSlamCapture
                : enableMoveCapture;

        if (!captureEnabled)
        {
            return;
        }

        // 도약 시점에 착지 영역을 확보하지 못한 경우
        // 불확실한 위치의 기물을 제거하지 않는다.

        if (!hadPendingArea)
        {
            Debug.LogWarning(
                "[BossSlamCapture] 착지 예정 영역이 없어 " +
                "Capture를 생략합니다.",
                this
            );

            return;
        }

        // 보드 외부 착지는 Capture 대상에서 제외한다.

        if (!IsBossAreaInsideBoard(expectedArea))
        {
            return;
        }

        if (!HasBoardOccupancy ||
            !OccupiedArea.Equals(expectedArea))
        {
            Debug.LogWarning(
                "[BossSlamCapture] 점유 영역 등록에 실패하여 " +
                "Capture를 생략합니다.",
                this
            );

            return;
        }

        if (battleManager == null)
        {
            Debug.LogWarning(
                "[BossSlamCapture] BattleManager를 연결하세요.",
                this
            );

            return;
        }

        bool resolved =
            battleManager.TryResolveBossSlamCapture(
                this,
                expectedArea,
                out int capturedCount
            );

        if (!resolved)
        {
            Debug.LogWarning(
                "[BossSlamCapture] 착지 Capture 처리 실패",
                this
            );

            return;
        }

        // <변경부분> 슬램일 때만 외부 기물 밀어내기
        // 착지 영역의 캡처 및 사망 효과 처리 이후 실행한다.

        if (isSlam)
        {
            battleManager.BeginSlamPush(
                expectedArea,
                pushDirection,
                pushTarget
            );
        }

        Debug.Log(
            $"[BossBattle] {(isSlam ? "Slam" : "Move")} Capture 완료 | " +
            $"Count: {capturedCount}",
            this
        );
    }


    // =====================================================
    // Landing
    // =====================================================

    // <변경부분>
    // 실제 Impact 이벤트에 맞춰
    // 착지 영역을 논리 점유로 확정한다.

    private void CommitBossLanding(
        BossMovementController source)
    {
        if (!isActiveAndEnabled ||
            !IsInitialized ||
            source == null ||
            source != movementController ||
            activeBossData == null)
        {
            return;
        }

        if (hasPendingLandingArea)
        {
            RectInt area =
                pendingLandingArea;

            ResetPendingLandingArea();

            ApplyBossLandingArea(area);

            return;
        }

        // 도약 시점에 영역을 계산하지 못한 경우
        // 현재 지면 위치를 기준으로 복구한다.

        ResetPendingLandingArea();

        RefreshAutomaticBossOccupancy();
    }


    // =====================================================
    // Movement Interrupted
    // =====================================================

    // <변경부분>
    // 이동 또는 Slam이 취소된 경우
    // 현재 보스가 실제로 멈춘 지면 위치로 재계산한다.

    public void NotifyBossMovementInterrupted(
        BossMovementController source)
    {
        if (!isActiveAndEnabled ||
            !IsInitialized ||
            source == null ||
            source != movementController)
        {
            return;
        }

        ClearBossOccupancy();

        RefreshAutomaticBossOccupancy();
    }


    // <변경부분>
    // 타일 반동 중 계산을 보류한 경우에만
    // Wave 종료 후 점유 영역을 다시 계산한다.
    //
    // 평상시에는 타일을 순회하거나
    // 월드 좌표를 매 프레임 계산하지 않는다.

    private void LateUpdate()
    {
        // <변경부분> 슬램 밀어내기 애니메이션 갱신
        if (battleManager != null)
        {
            battleManager.TickSlamPush(
                tileImpactWave
            );
        }

        if (!pendingLandingNeedsRefresh)
        {
            return;
        }

        if (!IsInitialized ||
            movementController == null)
        {
            ResetPendingLandingArea();

            return;
        }

        if (movementController.IsMoving)
        {
            return;
        }

        if (tileImpactWave != null &&
            tileImpactWave.IsPlaying)
        {
            return;
        }

        RefreshAutomaticBossOccupancy();
    }


    // =====================================================
    // Clear Boss
    // =====================================================

    // <변경부분>
    // 현재 생성된 보스 인스턴스와
    // 런타임 참조 및 상태를 모두 초기화한다.

    public void ClearBoss()
    {
        // <변경부분> 밀어내기 중 보스 제거 시
        // 기물 위치와 전투 입력 상태를 복구한다.

        if (battleManager != null)
        {
            battleManager.FinishSlamPush(
                tileImpactWave
            );

            // <변경부분>
            // 보스 소환 그룹 추적 정보 초기화

            // <변경부분>
            // 보스 제거 시 카메라 잠금 참조 해제

            if (battleManager.ZoomBoss == this)
            {
                battleManager.ZoomBoss = null;
            }


            battleManager.CancelBossAttackChance(this);

            battleManager.ClearBossSummonGroup();

            ResetAttackChanceState();
        }

        // <변경부분>
        // 보스 제거 전에 점유 정보를 먼저 해제한다.

        ClearBossOccupancy();

        GameObject previousBoss =
            bossInstance;

        bossInstance = null;

        activeBossData = null;

        movementController = null;

        slamController = null;

        animationController = null;

        maxHP = 0;

        currentHP = 0;


        if (previousBoss != null)
        {
            // Destroy는 프레임 마지막에 처리되므로
            // 기존 보스를 먼저 비활성화한다.
            //
            // 기존 Movement / Slam / Dust의 OnDisable을 통해
            // 진행 중인 이동 및 연출도 정리한다.

            previousBoss.SetActive(false);

            Destroy(previousBoss);
        }
    }


    // =====================================================
    // Clear Boss Stage
    // =====================================================

    // <변경부분>
    // 현재 생성된 보스뿐만 아니라
    // 스테이지에서 준비한 보스 데이터까지 모두 정리한다.
    //
    // ClearBoss:
    // 현재 생성된 보스 인스턴스와 전투 상태만 정리.
    //
    // ClearBossStage:
    // 보스 스테이지의 준비 데이터까지 모두 정리.

    public void ClearBossStage()
    {
        preparedBossData = null;

        ClearBoss();
    }


    private void OnDisable()
    {
        ClearBossStage();
    }


    // =====================================================
    // Boss Occupancy Gizmos
    // =====================================================

    // <변경부분>
    // 현재 보스가 논리적으로 점유하는 타일을
    // Scene View에서 확인할 수 있도록 표시한다.
    //
    // 실제 게임 화면이나 타일 Sprite는 변경하지 않는다.

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying ||
            !showOccupancyGizmos ||
            boardManager == null ||
            bossOccupancy == null ||
            !HasBoardOccupancy)
        {
            return;
        }

        Color previousColor =
            Gizmos.color;

        Gizmos.color =
            occupancyGizmoColor;

        RectInt area =
            OccupiedArea;

        for (int y = area.yMin;
             y < area.yMax;
             y++)
        {
            for (int x = area.xMin;
                 x < area.xMax;
                 x++)
            {
                Tile tile =
                    boardManager.GetTile(x, y);

                if (tile == null)
                {
                    continue;
                }

                Transform parent =
                    tile.transform.parent;

                Vector3 center =
                    tile.transform.position;

                Vector3 horizontal =
                    Vector3.right *
                    boardManager.TileWidthHalf;

                Vector3 vertical =
                    Vector3.up *
                    boardManager.TileHeightHalf;

                if (parent != null)
                {
                    horizontal =
                        parent.TransformVector(
                            horizontal
                        );

                    vertical =
                        parent.TransformVector(
                            vertical
                        );
                }

                Vector3 top =
                    center + vertical;

                Vector3 right =
                    center + horizontal;

                Vector3 bottom =
                    center - vertical;

                Vector3 left =
                    center - horizontal;

                Gizmos.DrawLine(top, right);
                Gizmos.DrawLine(right, bottom);
                Gizmos.DrawLine(bottom, left);
                Gizmos.DrawLine(left, top);

                float radius =
                    Mathf.Min(
                        horizontal.magnitude,
                        vertical.magnitude
                    ) * 0.15f;

                Gizmos.DrawSphere(
                    center,
                    radius
                );
            }
        }

        Gizmos.color =
            previousColor;
    }


    // =====================================================
    // Boss Occupancy Test
    // =====================================================

    [ContextMenu("Register Current Boss Occupancy")]
    private void RegisterCurrentBossOccupancyTest()
    {
        TryRegisterCurrentBossOccupancy();
    }


    [ContextMenu("Check Test Boss Occupancy")]
    private void CheckTestBossOccupancy()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        bool occupied =
            TryGetBossAt(
                testOccupancyTile,
                out GameObject foundBoss
            );

        string bossName =
            foundBoss != null
                ? foundBoss.name
                : "None";

        Debug.Log(
            $"[BossOccupancy] Tile: {testOccupancyTile} | " +
            $"Occupied: {occupied} | " +
            $"Boss: {bossName} | " +
            $"Total: {OccupiedTileCount}",
            this
        );
    }


    [ContextMenu("Clear Test Boss Occupancy")]
    private void ClearTestBossOccupancy()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        ClearBossOccupancy();

        Debug.Log(
            "[BossOccupancy] 보스 점유 해제 완료",
            this
        );
    }


    // =====================================================
    // Boss Test
    // =====================================================

    [ContextMenu("Initialize Test Boss")]
    private void InitializeTestBoss()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "[BossBattle] Play Mode에서 테스트하세요.",
                this
            );

            return;
        }

        if (testStageData == null ||
            !testStageData.IsBossBattle)
        {
            Debug.LogWarning(
                "[BossBattle] 보스가 설정된 Test Stage Data가 필요합니다.",
                this
            );

            return;
        }

        if (testSpawnPoint == null)
        {
            Debug.LogWarning(
                "[BossBattle] Test Spawn Point가 없습니다.",
                this
            );

            return;
        }

        TryInitialize(
            testStageData.bossBattleData,
            testSpawnPoint.position
        );
    }


    [ContextMenu("Clear Test Boss")]
    private void ClearTestBoss()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        ClearBoss();

        Debug.Log(
            "[BossBattle] 테스트 보스 초기화 완료.",
            this
        );
    }


    // =====================================================
    // Boss Stage Preparation Test
    // =====================================================

    // <변경부분>
    // 보스 Prefab을 생성하지 않고
    // 현재 Test Stage의 보스 데이터만 준비한다.

    [ContextMenu("Prepare Test Boss Stage")]
    private void PrepareTestBossStage()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        TryPrepareStage(
            testStageData
        );
    }


    // <변경부분>
    // 준비된 보스를 Test Spawn Point에 생성한다.

    [ContextMenu("Spawn Prepared Test Boss")]
    private void SpawnPreparedTestBoss()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (testSpawnPoint == null)
        {
            Debug.LogWarning(
                "[BossBattle] Test Spawn Point가 없습니다.",
                this
            );

            return;
        }

        TrySpawnPreparedBoss(
            testSpawnPoint.position
        );
    }


    // <변경부분>
    // 보스 인스턴스와 준비 데이터를 모두 초기화한다.

    [ContextMenu("Clear Test Boss Stage")]
    private void ClearTestBossStage()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        ClearBossStage();

        Debug.Log(
            "[BossBattle] 테스트 보스 스테이지 초기화 완료.",
            this
        );
    }
}
