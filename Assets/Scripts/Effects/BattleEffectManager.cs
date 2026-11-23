using System.Collections;
using UnityEngine;

// =====================================================
// Battle Effect Manager
// =====================================================

// <변경부분>
// 전투에서 사용하는 시각 이펙트를 관리한다.
//
// 담당:
// - BattleEffectDatabase에서 프리팹 조회
// - 이펙트 생성 위치 및 크기 설정
// - Spine / Sprite Renderer 정렬
// - 이펙트 생성 / 피격 / 파괴 / 제거
// - 공격 애니메이션 타이밍과 이펙트 동기화
//
// 전투 판정, 상태효과 소모, 흡수 결과,
// 실제 기물 이동 및 제거는 처리하지 않는다.
[DisallowMultipleComponent]
public class BattleEffectManager : MonoBehaviour
{
    [Header("Battle Effect Database")]

    [SerializeField]
    private BattleEffectDatabase effectDatabase;

    // =====================================================
    // Legacy Defense Shield Settings
    // =====================================================

    // <변경부분> 기존 Inspector에 저장된 방어막 설정값 보존.
    //
    // 새 BattleEffectDatabase로 이전하기 전까지
    // 기존 씬의 직렬화 데이터를 삭제하지 않는다.
    //
    // BattleEffectManagerEditor에서
    // "기존 방어막 설정 가져오기" 버튼으로 복사한다.
    [SerializeField, HideInInspector]
    private Vector3 defenseShieldLocalOffset =
        Vector3.zero;

    // <변경부분> 기존 방어막 크기 설정 보존.
    [SerializeField, HideInInspector, Min(0.01f)]
    private float defenseShieldUniformScale = 1f;


    // =====================================================
    // Effect Prefab Lookup
    // =====================================================

    // <변경부분> 데이터베이스에서
    // 지정된 이펙트 프리팹을 가져온다.
    private GameObject GetEffectPrefab(
        BattleEffectId effectId)
    {
        if (effectDatabase == null)
        {
            Debug.LogWarning(
                "BattleEffectManager: " +
                "BattleEffectDatabase가 연결되지 않았습니다."
            );

            return null;
        }

        return effectDatabase.GetPrefab(effectId);
    }


    // =====================================================
    // Defense Shield Renderer
    // =====================================================

    // <변경부분> 방어 대상 기물의 실제 렌더러를 찾는다.
    //
    // Spine MeshRenderer를 우선하고,
    // 표시 중인 Spine Renderer가 없다면
    // SpriteRenderer를 사용한다.
    private Renderer FindDefenseShieldSortingReference(
        Piece defendedPiece)
    {
        if (defendedPiece == null)
        {
            return null;
        }

        MeshRenderer[] meshRenderers =
            defendedPiece.GetComponentsInChildren<MeshRenderer>(
                true
            );

        for (int i = 0; i < meshRenderers.Length; i++)
        {
            MeshRenderer renderer = meshRenderers[i];

            if (renderer != null &&
                renderer.enabled &&
                renderer.gameObject.activeInHierarchy)
            {
                return renderer;
            }
        }

        SpriteRenderer[] spriteRenderers =
            defendedPiece.GetComponentsInChildren<SpriteRenderer>(
                true
            );

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            SpriteRenderer renderer = spriteRenderers[i];

            if (renderer != null &&
                renderer.enabled &&
                renderer.gameObject.activeInHierarchy)
            {
                return renderer;
            }
        }

        return null;
    }


    // =====================================================
    // Defense Shield Spawn
    // =====================================================

    // <변경부분> 방어 대상의 현재 위치에
    // 육각형 구체 방어막을 생성한다.
    //
    // 기물의 형제 오브젝트로 생성하므로
    // 대상이 제거되어도 파편 연출을 유지할 수 있다.
    private HexagonalShieldEffect CreateDefenseShield(
       Piece defendedPiece)
    {
        if (defendedPiece == null)
        {
            return null;
        }

        GameObject prefab =
            GetEffectPrefab(
                BattleEffectId.DefenseShield
            );

        if (prefab == null)
        {
            return null;
        }

        // <변경부분> 방어막의 프리팹 외 설정값도
        // BattleEffectDatabase에서 가져온다.
        BattleEffectEntry effectSettings =
            effectDatabase.GetEntry(
                BattleEffectId.DefenseShield
            );

        // <변경부분> 데이터베이스에 설정이 있으면
        // 개별 이펙트의 설정을 사용한다.
        //
        // 설정 데이터가 없는 예외 상황에만
        // 기존 직렬화된 값을 사용한다.
        Vector3 localOffset =
            effectSettings != null
                ? effectSettings.localOffset
                : defenseShieldLocalOffset;

        float uniformScale =
            effectSettings != null
                ? effectSettings.uniformScale
                : defenseShieldUniformScale;

        // <변경부분> 잘못된 프리팹 연결을 검사한다.
        if (prefab.GetComponent<HexagonalShieldEffect>() == null)
        {
            Debug.LogError(
                "BattleEffectManager: " +
                "DefenseShield 프리팹에 " +
                "HexagonalShieldEffect가 없습니다."
            );

            return null;
        }

        Renderer sortingReference =
            FindDefenseShieldSortingReference(
                defendedPiece
            );

        // <변경부분> 기존 방어막과 동일하게
        // 방어 대상 기물의 부모 아래에 생성한다.
        GameObject instance =
            Instantiate(
                prefab,
                defendedPiece.transform.parent
            );

        HexagonalShieldEffect shield =
            instance.GetComponent<HexagonalShieldEffect>();

        // <변경부분> 기존 프리팹의 크기와 회전값 유지.
        // 균일 배율은 데이터베이스의 개별 설정을 사용한다.
        shield.transform.localScale =
            prefab.transform.localScale *
            Mathf.Max(
                0.01f,
                uniformScale
            );

        shield.transform.localRotation =
            prefab.transform.localRotation;

        // <변경부분> 기물 로컬 기준 Offset을
        // 월드 위치로 변환해 방어막 중심을 배치한다.
        // 위치 보정값은 데이터베이스에서 가져온다.
        shield.transform.position =
            defendedPiece.transform.TransformPoint(
                localOffset
            );

        // <변경부분> 실제 기물의 Renderer를 기준으로
        // 방어막 앞면과 뒷면을 정렬한다.
        shield.sortingReference =
            sortingReference;

        if (sortingReference != null)
        {
            shield.sortingLayerName =
                sortingReference.sortingLayerName;

            shield.orderInLayer =
                sortingReference.sortingOrder;
        }

        // <변경부분> 위치 및 정렬 설정이 완료된 뒤
        // 방어막의 무작위 패널 조립을 시작한다.
        shield.PlaySpawn();

        return shield;
    }


    // =====================================================
    // Defense Shield Hit
    // =====================================================

    // <변경부분> 방어 성공 순간
    // 방어막의 반짝임과 충격파를 재생한다.
    private void HitDefenseShield(
        HexagonalShieldEffect shield)
    {
        if (shield == null)
        {
            return;
        }

        shield.PlayHit();

        // <변경부분> 피격 연출이 끝난 뒤 제거한다.
        Destroy(
            shield.gameObject,
            shield.hitFlashDuration + 0.05f
        );
    }


    // =====================================================
    // Defense Shield Break
    // =====================================================

    // <변경부분> 방어 관통 시
    // 육각형 패널이 산산조각 나는 연출을 실행한다.
    private void BreakDefenseShield(
        HexagonalShieldEffect shield)
    {
        if (shield == null)
        {
            return;
        }

        shield.PlayBreak();

        // <변경부분> 파편 애니메이션이 끝난 뒤 제거.
        Destroy(
            shield.gameObject,
            shield.breakDuration + 0.05f
        );
    }


    // =====================================================
    // Defense Shield Cancel
    // =====================================================

    // <변경부분> 공격 중단 등으로
    // 충격 콜백이 실행되지 않았다면 즉시 정리한다.
    private void CancelDefenseShield(
        HexagonalShieldEffect shield)
    {
        if (shield == null)
        {
            return;
        }

        shield.StopEffect();

        Destroy(shield.gameObject);
    }


    // =====================================================
    // Blocked Attack Effect Routine
    // =====================================================

    // <변경부분> 기존 방어 성공 공격 애니메이션에
    // 방어막 생성 및 충격 연출을 연결한다.
    //
    // Defence 보유 여부는 공격 시작 시점에 확인한다.
    // 공격 판정과 상태효과 소모는 변경하지 않는다.
    public IEnumerator PlayBlockedAttackWithShield(
        PieceManager pieceManager,
        Piece attacker,
        Piece defendedPiece,
        Vector3 targetWorldPosition)
    {
        if (pieceManager == null)
        {
            yield break;
        }

        HexagonalShieldEffect shield = null;

        bool impactTriggered = false;

        bool hasDefence =
            defendedPiece != null &&
            defendedPiece.HasStatusEffect(
                StatusEffectType.Defence
            );

        yield return
            pieceManager.PlayPieceBlockedAttackMoveAnimation(
                attacker,
                targetWorldPosition,
                () =>
                {
                    // <변경부분> 공격자가 공중으로
                    // 도약하기 시작하는 순간 방어막 생성.
                    if (hasDefence)
                    {
                        shield = CreateDefenseShield(
                            defendedPiece
                        );
                    }
                },
                () =>
                {
                    // <변경부분> 실제 방어 충격 순간.
                    impactTriggered = true;

                    if (shield != null)
                    {
                        HitDefenseShield(shield);
                    }
                }
            );

        // <변경부분> 충격에 도달하지 못하고
        // 공격이 중단된 경우 남은 방어막을 정리한다.
        if (impactTriggered == false)
        {
            CancelDefenseShield(shield);
        }
    }


    // =====================================================
    // Normal / Absorb Attack Effect Routine
    // =====================================================

    // <변경부분> 일반 공격 및 흡수 공격의
    // 기존 애니메이션을 변경하지 않고
    // 방어막 생성과 관통 파괴를 동기화한다.
    //
    // 기존 카메라 시네마틱 / 흡수 처리 등은
    // onImpact 콜백으로 그대로 전달받는다.
    public IEnumerator PlayAttackWithShield(
        PieceManager pieceManager,
        Piece attacker,
        Piece defendedPiece,
        Vector3 targetWorldPosition,
        bool isAbsorbAction,
        System.Action onImpact)
    {
        if (pieceManager == null)
        {
            yield break;
        }

        HexagonalShieldEffect shield = null;

        bool impactTriggered = false;

        bool hasDefence =
            defendedPiece != null &&
            defendedPiece.HasStatusEffect(
                StatusEffectType.Defence
            );

        yield return
            pieceManager.PlayPieceAttackMoveAnimation(
                attacker,
                targetWorldPosition,
                isAbsorbAction,
                () =>
                {
                    // <변경부분> 실제 내려찍기 충돌 순간.
                    impactTriggered = true;

                    if (shield != null)
                    {
                        BreakDefenseShield(shield);
                    }

                    // <변경부분> 기존 전투 처리 콜백은
                    // 방어막 파괴 호출 이후 그대로 실행.
                    onImpact?.Invoke();
                },
                () =>
                {
                    // <변경부분> 공격자의 첫 도약 시작 시점.
                    if (hasDefence)
                    {
                        shield = CreateDefenseShield(
                            defendedPiece
                        );
                    }
                }
            );

        // <변경부분> 공격이 정상 충격 지점에
        // 도달하지 못했을 경우에만 정리한다.
        if (impactTriggered == false)
        {
            CancelDefenseShield(shield);
        }
    }
}
