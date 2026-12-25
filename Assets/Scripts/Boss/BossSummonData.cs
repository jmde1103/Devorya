using System;
using UnityEngine;

[CreateAssetMenu(
    fileName = "BossSummonData",
    menuName = "Devorya/Boss/Boss Summon Data")]
public class BossSummonData : ScriptableObject
{
    [Serializable]
    public class SummonEntry
    {
        [InspectorName("기물 데이터")]
        public PieceData pieceData;

        [Min(1)]
        [InspectorName("등장 가중치")]
        public int weight = 1;
    }


    // =====================================================
    // Fixed Summon
    // =====================================================

    [Header("고정 소환")]

    [InspectorName("고정 소환 기물")]
    public PieceData[] fixedPieces =
        new PieceData[0];


    // =====================================================
    // Random Summon
    // =====================================================

    [Header("랜덤 소환")]

    [Min(0)]
    [InspectorName("랜덤 소환 수량")]
    public int randomCount = 5;

    [InspectorName("랜덤 소환 목록")]
    public SummonEntry[] randomPieces =
        new SummonEntry[0];


    // =====================================================
    // Summon Area
    // =====================================================

    [Header("소환 영역")]

    [InspectorName("전체 보드 사용")]
    public bool useEntireBoard = true;

    [InspectorName("소환 허용 영역")]
    public RectInt summonArea =
        new RectInt(0, 3, 5, 3);


    // =====================================================
    // 개별 소환 위치 설정
    // =====================================================

    public enum SummonPositionMode
    {
        [InspectorName("랜덤 위치")]
        Random = 0,

        [InspectorName("지정 위치")]
        Fixed = 1
    }


    [Serializable]
    public struct SummonPosition
    {
        public SummonPositionMode mode;

        public Vector2Int position;
    }


    // 고정 기물의 소환 순번별 위치

    public SummonPosition[] fixedPositions =
        new SummonPosition[0];


    // 랜덤 기물의 소환 순번별 위치

    public SummonPosition[] randomPositions =
        new SummonPosition[0];


    // 기존 데이터 호환을 위해
    // 위치 설정이 없으면 랜덤 위치로 처리한다.

    public SummonPosition GetSummonPosition(
        bool isFixedPiece,
        int index)
    {
        SummonPosition[] positions =
            isFixedPiece
                ? fixedPositions
                : randomPositions;

        if (positions == null ||
            index < 0 ||
            index >= positions.Length)
        {
            return default;
        }

        return positions[index];
    }


    // =====================================================
    // Random Selection
    // =====================================================

    public PieceData PickRandomPiece()
    {
        if (randomPieces == null)
        {
            return null;
        }

        float totalWeight = 0f;

        PieceData lastValid = null;

        foreach (var entry in randomPieces)
        {
            if (entry == null ||
                entry.pieceData == null ||
                entry.weight <= 0)
            {
                continue;
            }

            totalWeight += entry.weight;

            lastValid = entry.pieceData;
        }

        if (totalWeight <= 0f)
        {
            return null;
        }

        float value =
            UnityEngine.Random.value * totalWeight;

        foreach (var entry in randomPieces)
        {
            if (entry == null ||
                entry.pieceData == null ||
                entry.weight <= 0)
            {
                continue;
            }

            value -= entry.weight;

            if (value < 0f)
            {
                return entry.pieceData;
            }
        }

        return lastValid;
    }
}
