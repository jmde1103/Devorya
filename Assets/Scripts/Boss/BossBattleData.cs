using UnityEngine;

// <변경부분>
// 보스 전투에서 사용하는 보스별 고정 설정 데이터.
//
// 실제 HP 변화, 현재 위치, 페이즈, 공격 가능 여부 등
// 런타임 상태는 별도의 BossBattleController에서 관리한다.
//
// 하나의 BossBattleData를 여러 Stage에서 재사용할 수 있으며,
// 일반 기물의 PieceData와는 독립적으로 관리한다.

[CreateAssetMenu(
    fileName = "BossBattleData",
    menuName = "Devorya/Battle/Boss Battle Data")]
public class BossBattleData : ScriptableObject
{
    // =====================================================
    // Basic Settings
    // =====================================================

    [Header("Basic Settings")]

    // 보스의 고정 식별 ID.
    //
    // 이후 저장 데이터 및 보스 데이터 식별에 사용한다.
    // Asset 이름이나 표시 이름이 변경되어도
    // 확정된 ID는 변경하지 않는다.

    [Tooltip("저장 및 데이터 식별에 사용할 보스 고정 ID")]
    public string bossId;


    // 개발자가 Inspector에서 확인할 보스 이름.
    //
    // 실제 게임 UI에 표시되는 이름의 Localization은
    // 이후 보스 UI 개발 단계에서 연결한다.

    public string bossName;


    // 개발자가 확인하기 위한 보스 설명 및 메모.

    [TextArea(2, 5)]
    public string description;


    // 실제 전투에서 생성할 보스 프리팹.
    //
    // 일반 기물의 Piece Prefab과 분리하며,
    // 기존 보스 이동 및 애니메이션 컴포넌트를 사용한다.

    public GameObject bossPrefab;


    // =====================================================
    // Health Settings
    // =====================================================

    [Header("Health Settings")]

    // 보스의 최대 HP.
    //
    // 현재 HP는 이 Asset에 저장하지 않고
    // 런타임 보스 전투 시스템에서 별도로 관리한다.

    [Min(1)]
    public int maxHP = 1;


    // =====================================================
    // Occupancy Settings
    // =====================================================

    [Header("Occupancy Settings")]

    // 보스가 실제 전투에서 점유할 타일 크기.
    //
    // X: 가로 타일 개수
    // Y: 세로 타일 개수
    //
    // 젤루 보스: 3 x 3
    // 이후 다른 보스는 2 x 2 등의 크기를 사용할 수 있다.
    //
    // 실제 점유 좌표 계산은 보스 전투 시스템에서 담당한다.

    public Vector2Int occupancySize =
        new Vector2Int(3, 3);


    // =====================================================
    // Boss Automatic Return
    // =====================================================

    public enum BossReturnTargetMode
    {
        RemainingEnemyPiece = 0,
        FixedBoardPosition = 1
    }


    [Header("Boss Automatic Return")]

    [Tooltip("보스 자동 복귀 시스템 활성화")]
    public bool enableAutomaticReturn = false;


    [Tooltip("소환된 적군 King이 캡처되면 복귀")]
    public bool returnOnKingCaptured = true;


    [Tooltip("남은 소환 기물 수에 따라 복귀")]
    public bool returnOnRemainingPieces = true;


    [Min(0)]
    [Tooltip("남은 소환 기물이 해당 수량 이하이면 복귀")]
    public int remainingPieceCount = 1;


    // =====================================================
    // Boss Return Target
    // =====================================================

    [Header("Boss Return Target")]

    [Tooltip("생존 소환 기물 또는 지정된 타일을 선택")]
    public BossReturnTargetMode returnTargetMode =
        BossReturnTargetMode.RemainingEnemyPiece;


    [Tooltip("고정 복귀 좌표 및 생존 기물이 없을 때 사용할 좌표")]
    public Vector2Int returnBoardTile =
        new Vector2Int(2, 3);


    [Tooltip("보스 자동 복귀 조건 및 목표 위치 로그")]
    public bool showAutomaticReturnLog = true;


    // =====================================================
    // Validation
    // =====================================================

    // 외부 시스템에서 보스 데이터의
    // 기본 유효성을 검사할 때 사용한다.

    public bool IsValid()
    {
        return IsValid(out _);
    }


    // <변경부분>
    // 데이터가 유효하지 않은 경우
    // 실패 원인도 함께 반환한다.
    //
    // 이후 보스 전용 Editor에서도 재사용할 수 있다.

    public bool IsValid(out string errorMessage)
    {
        errorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(bossId))
        {
            errorMessage =
                "Boss ID가 지정되지 않았습니다.";

            return false;
        }

        if (bossPrefab == null)
        {
            errorMessage =
                "Boss Prefab이 지정되지 않았습니다.";

            return false;
        }

        if (bossPrefab.GetComponent<
                BossMovementController>() == null)
        {
            errorMessage =
                "Boss Prefab의 Root에 " +
                "BossMovementController가 없습니다.";

            return false;
        }

        if (bossPrefab.GetComponentInChildren<
                BossSpineAnimationController>(
                    true) == null)
        {
            errorMessage =
                "Boss Prefab에 " +
                "BossSpineAnimationController가 없습니다.";

            return false;
        }

        if (maxHP <= 0)
        {
            errorMessage =
                "Boss Max HP는 1 이상이어야 합니다.";

            return false;
        }

        if (occupancySize.x <= 0 ||
            occupancySize.y <= 0)
        {
            errorMessage =
                "Boss Occupancy Size는 " +
                "가로와 세로 모두 1 이상이어야 합니다.";

            return false;
        }

        return true;
    }
}
