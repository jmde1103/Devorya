using UnityEngine;

// <변경부분>
// 보스 도약 및 착지 시 사용하는 공용 지면 Wave 설정.
//
// Move Takeoff / Move Impact /
// Slam Takeoff / Slam Impact에서 재사용한다.
//
// 실제 Wave 재생 및 Transform 관리는
// 기존 Wave Controller에서 담당한다.

[System.Serializable]
public class BossGroundWaveSettings
{
    // =====================================================
    // Activation
    // =====================================================

    [Header("Activation")]

    public bool enableWave = true;


    // =====================================================
    // Wave Settings
    // =====================================================

    [Header("Wave Settings")]

    [Min(0f)]
    public float waveHeight = 0.06f;

    [Min(0f)]
    public float waveInterval = 0.025f;

    [Min(0.01f)]
    public float bounceDuration = 0.22f;


    // =====================================================
    // Distance Settings
    // =====================================================

    [Header("Distance Settings")]

    // 보스 점유 영역으로부터의 최대 전달 거리.
    // 0이면 보스 점유 영역 내부만 영향을 받는다.

    [Min(0f)]
    public float maximumWaveRange = 1f;

    [Range(0f, 1f)]
    public float distanceFalloff = 0.65f;

    [Range(0f, 1f)]
    public float minimumStrength = 0.15f;


    // =====================================================
    // Affect Targets
    // =====================================================

    [Header("Affect Targets")]

    public bool affectOccupiedTiles = true;

    public bool affectPieces = true;

    public bool affectBackgroundTiles = true;

    public bool useUnscaledTime = false;


    // =====================================================
    // Bounce Curve
    // =====================================================

    [Header("Bounce Curve")]

    public AnimationCurve bounceCurve =
        new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.12f, -0.25f),
            new Keyframe(0.32f, 1f),
            new Keyframe(0.65f, 0f),
            new Keyframe(0.80f, -0.08f),
            new Keyframe(1f, 0f)
        );


    // =====================================================
    // Validation
    // =====================================================

    public bool IsValid()
    {
        return
            enableWave &&
            waveHeight > 0f &&
            waveInterval >= 0f &&
            bounceDuration > 0f &&
            maximumWaveRange >= 0f &&
            distanceFalloff >= 0f &&
            distanceFalloff <= 1f &&
            minimumStrength >= 0f &&
            minimumStrength <= 1f &&
            bounceCurve != null &&
            bounceCurve.length > 0;
    }
}
