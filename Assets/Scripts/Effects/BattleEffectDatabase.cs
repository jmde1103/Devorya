using System.Collections.Generic;
using UnityEngine;

// <변경부분> 전투에서 사용하는 이펙트의 고유 식별자.
// 신규 이펙트를 추가할 때 이 목록을 확장한다.
public enum BattleEffectId
{
    DefenseShield = 0,

    // <변경부분> 검은색 픽셀 폭발 이펙트.
    BlackPixelBurstEffect = 1
}

// <변경부분> 개별 이펙트와 프리팹 연결 정보.
[System.Serializable]
public class BattleEffectEntry
{
    [Tooltip("이펙트 종류")]
    public BattleEffectId effectId;

    [Tooltip("실제로 생성할 이펙트 프리팹")]
    public GameObject prefab;

    // <변경부분> 대상 기물의 로컬 좌표 기준 위치 보정.
    // 각 이펙트마다 독립적으로 설정한다.
    [Tooltip("대상 기물의 로컬 좌표 기준 위치 보정")]
    public Vector3 localOffset = Vector3.zero;

    // <변경부분> 원본 프리팹의 크기에 곱할 배율.
    // 각 이펙트마다 독립적으로 설정한다.
    [Tooltip("원본 프리팹에 적용할 균일 크기 배율")]
    [Min(0.01f)]
    public float uniformScale = 1f;
}

// =====================================================
// Battle Effect Database
// =====================================================

// <변경부분>
// 전투 이펙트의 프리팹 참조를 한곳에서 관리한다.
//
// BattleManager는 이펙트 프리팹을 직접 보관하지 않는다.
// BattleEffectManager가 ID를 통해 프리팹을 조회한다.
//
// 신규 이펙트가 늘어나더라도
// BattleManager의 SerializeField를 늘리지 않는다.
[CreateAssetMenu(
    fileName = "BattleEffectDatabase",
    menuName = "Devorya/Battle/Battle Effect Database"
)]
public class BattleEffectDatabase : ScriptableObject
{
    [Header("Battle Effect List")]

    [SerializeField]
    private List<BattleEffectEntry> effects =
        new List<BattleEffectEntry>();

    // <변경부분> 이펙트 ID를 기준으로 등록된
    // 프리팹을 찾아 반환한다.
    public GameObject GetPrefab(BattleEffectId effectId)
    {
        BattleEffectEntry entry = GetEntry(effectId);

        return entry != null
            ? entry.prefab
            : null;
    }

    // <변경부분> 이펙트 ID에 해당하는 전체 설정을 반환한다.
    //
    // 프리팹, 위치 보정, 크기를 하나의 데이터에서 조회한다.
    // 기존 BattleEffectId 값과 등록 순서는 변경하지 않는다.
    public BattleEffectEntry GetEntry(
        BattleEffectId effectId)
    {
        if (effects == null)
        {
            return null;
        }

        for (int i = 0; i < effects.Count; i++)
        {
            BattleEffectEntry entry = effects[i];

            if (entry == null)
            {
                continue;
            }

            if (entry.effectId != effectId)
            {
                continue;
            }

            return entry;
        }

        return null;
    }
}
