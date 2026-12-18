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


        // -------------------------------------------------
        // 런타임 데이터 초기화
        // -------------------------------------------------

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
    // Clear Boss
    // =====================================================

    // <변경부분>
    // 현재 생성된 보스 인스턴스와
    // 런타임 참조 및 상태를 모두 초기화한다.

    public void ClearBoss()
    {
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
