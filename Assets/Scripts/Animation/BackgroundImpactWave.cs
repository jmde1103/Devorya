using System.Collections.Generic;
using UnityEngine;

// <변경부분>
// 배경 타일과 장식물에 지면 충격파를 적용한다.
//
// BattleScene에서는 BattleTileImpactWave의
// 재생 시간을 전달받아 동일한 시간으로 움직인다.
//
// EventScene에서는 독립적인 충격파 재생을 지원한다.
//
// 기존 BackgroundManager의 생성 및 저장 데이터는
// 변경하지 않는다.

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class BackgroundImpactWave : MonoBehaviour
{
    // =====================================================
    // References
    // =====================================================

    [Header("References")]

    [SerializeField]
    private Transform backgroundTileParent;

    [SerializeField]
    private Transform decorationParent;


    // =====================================================
    // Preview Safety
    // =====================================================

    [Header("Capture Preview")]

    [SerializeField]
    private bool enableCapturePreview = false;


    // =====================================================
    // Background Wave Settings
    // =====================================================

    [Header("Background Wave Settings")]

    [SerializeField, Min(0f)]
    private float heightMultiplier = 0.65f;

    [SerializeField, Min(0.01f)]
    private float maximumWaveRange = 6f;

    [SerializeField]
    private AnimationCurve distanceFalloffCurve =
        AnimationCurve.EaseInOut(
            0f, 1f,
            1f, 0f
        );

    [SerializeField]
    private bool affectDecorations = true;

    [SerializeField]
    private bool affectBackgroundUnderBoard = false;


    // =====================================================
    // Standalone Wave Settings
    // =====================================================

    [Header("Standalone Wave Settings")]

    [SerializeField, Min(0f)]
    private float standaloneWaveHeight = 0.35f;

    [SerializeField, Min(0f)]
    private float standaloneWaveInterval = 0.065f;

    [SerializeField, Min(0.01f)]
    private float standaloneBounceDuration = 0.55f;

    [SerializeField]
    private bool standaloneUseUnscaledTime = false;

    [SerializeField]
    private AnimationCurve standaloneBounceCurve =
        new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.15f, 1f),
            new Keyframe(0.47f, 0f),
            new Keyframe(0.60f, -0.12f),
            new Keyframe(0.76f, 0.20f),
            new Keyframe(0.90f, -0.04f),
            new Keyframe(1f, 0f)
        );


    // =====================================================
    // Standalone Test
    // =====================================================

    [Header("Standalone Test")]

    [SerializeField]
    private Transform testImpactPoint;

    [SerializeField]
    private Vector2Int testImpactSize =
        Vector2Int.one;


    // =====================================================
    // Runtime
    // =====================================================

    private readonly List<WaveTarget> activeTargets =
        new List<WaveTarget>();

    private readonly Dictionary<Vector2Int, WaveTarget>
        tileTargets =
            new Dictionary<Vector2Int, WaveTarget>();

    private Transform heightReference;

    private bool linkedPlayback;

    private int playbackVersion;

    private int startFrame;

    private float elapsedTime;

    public bool IsPlaying { get; private set; }


    // =====================================================
    // Grid Frame
    // =====================================================

    // <변경부분>
    // 실제 타일의 월드 위치를 이용하여
    // 아이소메트릭 격자의 기준축을 계산한다.
    //
    // 배경과 배틀 보드의 원점이 다르거나
    // WorldRoot가 확대되어 있어도 대응한다.

    private struct GridFrame
    {
        public Vector2 origin;

        public Vector2 axisX;

        public Vector2 axisY;

        public float determinant;

        public bool IsValid =>
            Mathf.Abs(determinant) > 0.000001f;

        public Vector2 WorldToGrid(
            Vector3 worldPosition)
        {
            Vector2 delta =
                (Vector2)worldPosition - origin;

            return new Vector2(
                (
                    delta.x * axisY.y -
                    delta.y * axisY.x
                ) / determinant,

                (
                    axisX.x * delta.y -
                    axisX.y * delta.x
                ) / determinant
            );
        }
    }

    private static GridFrame CreateGridFrame(
        Vector2 origin,
        Vector2 axisX,
        Vector2 axisY)
    {
        return new GridFrame
        {
            origin = origin,

            axisX = axisX,

            axisY = axisY,

            determinant =
                axisX.x * axisY.y -
                axisX.y * axisY.x
        };
    }


    // =====================================================
    // Wave Target
    // =====================================================

    private sealed class WaveTarget
    {
        public Transform target;

        public Transform parent;

        public Vector3 originalLocalPosition;

        public Vector3 lastAppliedLocalPosition;

        public float delay;

        public float strength;

        public bool IsUnchanged()
        {
            return
                target != null &&
                target.parent == parent &&
                (
                    target.localPosition -
                    lastAppliedLocalPosition
                ).sqrMagnitude <= 0.00000001f;
        }

        public void ApplyWorldOffset(
            Vector3 worldOffset)
        {
            Vector3 localOffset =
                parent != null
                    ? parent.InverseTransformVector(
                        worldOffset
                    )
                    : worldOffset;

            lastAppliedLocalPosition =
                originalLocalPosition +
                localOffset;

            target.localPosition =
                lastAppliedLocalPosition;
        }

        public void Restore()
        {
            if (!IsUnchanged())
            {
                return;
            }

            target.localPosition =
                originalLocalPosition;

            lastAppliedLocalPosition =
                originalLocalPosition;
        }
    }


    // =====================================================
    // Preview Validation
    // =====================================================

    private bool CanBegin()
    {
        return
            Application.isPlaying &&
            isActiveAndEnabled &&
            enableCapturePreview &&
            !IsPlaying &&
            backgroundTileParent != null &&
            backgroundTileParent.gameObject.activeInHierarchy &&
            maximumWaveRange > 0f &&
            heightMultiplier > 0f;
    }


    // =====================================================
    // Battle Board Grid Frame
    // =====================================================

    private bool TryGetBoardFrame(
        BoardManager boardManager,
        out GridFrame frame,
        out Transform referenceParent)
    {
        frame = default;

        referenceParent = null;

        if (boardManager == null ||
            boardManager.Width < 2 ||
            boardManager.Height < 2)
        {
            return false;
        }

        Tile originTile =
            boardManager.GetTile(0, 0);

        Tile xTile =
            boardManager.GetTile(1, 0);

        Tile yTile =
            boardManager.GetTile(0, 1);

        if (originTile == null ||
            xTile == null ||
            yTile == null)
        {
            return false;
        }

        Vector2 origin =
            originTile.transform.position;

        Vector2 axisX =
            (Vector2)xTile.transform.position -
            origin;

        Vector2 axisY =
            (Vector2)yTile.transform.position -
            origin;

        frame =
            CreateGridFrame(
                origin,
                axisX,
                axisY
            );

        referenceParent =
            originTile.transform.parent;

        return frame.IsValid;
    }


    // =====================================================
    // Background Grid Frame
    // =====================================================

    // <변경부분>
    // BattleScene이 없는 EventScene에서도
    // 기존 배경 타일의 좌표 및 월드 위치만으로
    // 아이소메트릭 격자를 계산한다.

    private bool TryGetBackgroundFrame(
        BackgroundTile[] tiles,
        out GridFrame frame)
    {
        frame = default;

        if (tiles == null ||
            tiles.Length < 3)
        {
            return false;
        }

        BackgroundTile originTile =
            tiles[0];

        BackgroundTile secondTile = null;

        Vector2 gridA = Vector2.zero;

        for (int i = 1; i < tiles.Length; i++)
        {
            BackgroundTile candidate =
                tiles[i];

            gridA = new Vector2(
                candidate.X - originTile.X,
                candidate.Y - originTile.Y
            );

            if (gridA.sqrMagnitude > 0f)
            {
                secondTile = candidate;

                break;
            }
        }

        if (secondTile == null)
        {
            return false;
        }

        Vector2 originWorld =
            originTile.transform.position;

        Vector2 worldA =
            (Vector2)secondTile.transform.position -
            originWorld;

        for (int i = 1; i < tiles.Length; i++)
        {
            BackgroundTile candidate =
                tiles[i];

            Vector2 gridB =
                new Vector2(
                    candidate.X - originTile.X,
                    candidate.Y - originTile.Y
                );

            float det =
                gridA.x * gridB.y -
                gridA.y * gridB.x;

            if (Mathf.Abs(det) < 0.000001f)
            {
                continue;
            }

            Vector2 worldB =
                (Vector2)candidate.transform.position -
                originWorld;

            Vector2 axisX =
                (
                    worldA * gridB.y -
                    worldB * gridA.y
                ) / det;

            Vector2 axisY =
                (
                    worldB * gridA.x -
                    worldA * gridB.x
                ) / det;

            Vector2 origin =
                originWorld -
                axisX * originTile.X -
                axisY * originTile.Y;

            frame =
                CreateGridFrame(
                    origin,
                    axisX,
                    axisY
                );

            if (frame.IsValid)
            {
                return true;
            }
        }

        return false;
    }


    // =====================================================
    // Linked Battle Wave
    // =====================================================

    // <변경부분>
    // 기존 배틀 타일 충격파와 같은 격자 및
    // 동일한 거리 계산 규칙을 사용한다.

    public bool TryBeginBoardWave(
     BoardManager boardManager,
     RectInt occupiedArea,
     bool affectOccupiedTiles,
     float waveInterval,
     float distanceFalloff,
     float minimumStrength,
     out int waveVersion)
    {
        // <변경부분>
        // 기존 호출에서는 Inspector의 배경 Wave 범위와
        // 기존 거리별 감쇠 방식을 유지한다.

        return TryBeginBoardWaveInternal(
            boardManager,
            occupiedArea,
            affectOccupiedTiles,
            waveInterval,
            distanceFalloff,
            minimumStrength,
            maximumWaveRange,
            true,
            out waveVersion
        );
    }


    // <변경부분>
    // Takeoff / Impact 등 개별 연출에서
    // 원하는 배경 Wave 전달 범위를 지정할 수 있다.
    //
    // 신규 Wave에서는 배틀 타일과 동일한
    // 전달 범위 및 거리별 감쇠 방식을 사용한다.

    public bool TryBeginBoardWave(
        BoardManager boardManager,
        RectInt occupiedArea,
        bool affectOccupiedTiles,
        float waveInterval,
        float distanceFalloff,
        float minimumStrength,
        float requestedWaveRange,
        out int waveVersion)
    {
        return TryBeginBoardWaveInternal(
            boardManager,
            occupiedArea,
            affectOccupiedTiles,
            waveInterval,
            distanceFalloff,
            minimumStrength,
            requestedWaveRange,
            false,
            out waveVersion
        );
    }


    // =====================================================
    // Internal Linked Wave
    // =====================================================

    private bool TryBeginBoardWaveInternal(
        BoardManager boardManager,
        RectInt occupiedArea,
        bool affectOccupiedTiles,
        float waveInterval,
        float distanceFalloff,
        float minimumStrength,
        float requestedWaveRange,
        bool useLegacySettings,
        out int waveVersion)
    {
        waveVersion = 0;

        if (!CanBegin())
        {
            return false;
        }

        if (requestedWaveRange < 0f ||
            float.IsNaN(requestedWaveRange) ||
            float.IsInfinity(requestedWaveRange))
        {
            return false;
        }

        if (occupiedArea.width <= 0 ||
            occupiedArea.height <= 0)
        {
            return false;
        }

        if (!TryGetBoardFrame(
                boardManager,
                out GridFrame frame,
                out Transform referenceParent))
        {
            Debug.LogWarning(
                "[BackgroundImpactWave] " +
                "배틀 보드 기준축 계산 실패.",
                this
            );

            return false;
        }

        BackgroundTile[] tiles =
            backgroundTileParent
                .GetComponentsInChildren<BackgroundTile>(
                    false
                );

        Vector2 areaMin =
            new Vector2(
                occupiedArea.xMin,
                occupiedArea.yMin
            );

        Vector2 areaMax =
            new Vector2(
                occupiedArea.xMax - 1,
                occupiedArea.yMax - 1
            );

        return PrepareWave(
     tiles,
     frame,
     areaMin,
     areaMax,
     boardManager,
     referenceParent,
     affectOccupiedTiles,
     waveInterval,
     distanceFalloff,
     minimumStrength,
     requestedWaveRange,
     useLegacySettings,
     true,
     out waveVersion
 );
    }


    // =====================================================
    // Standalone World Wave
    // =====================================================

    // <변경부분>
    // EventScene에서 원하는 월드 위치를 기준으로
    // 독립적인 배경 충격파를 실행한다.
    //
    // BoardManager / PieceManager가 필요하지 않다.

    public bool TryPlayWorldWave(
        Vector3 worldPosition,
        Vector2Int impactSize)
    {
        if (!CanBegin() ||
            impactSize.x <= 0 ||
            impactSize.y <= 0)
        {
            return false;
        }

        BackgroundTile[] tiles =
            backgroundTileParent
                .GetComponentsInChildren<BackgroundTile>(
                    false
                );

        if (!TryGetBackgroundFrame(
                tiles,
                out GridFrame frame))
        {
            Debug.LogWarning(
                "[BackgroundImpactWave] " +
                "배경 격자의 기준축을 계산할 수 없습니다.",
                this
            );

            return false;
        }

        Vector2 center =
            frame.WorldToGrid(
                worldPosition
            );

        Vector2 halfSize =
            new Vector2(
                (impactSize.x - 1) * 0.5f,
                (impactSize.y - 1) * 0.5f
            );

        return PrepareWave(
     tiles,
     frame,
     center - halfSize,
     center + halfSize,
     null,
     backgroundTileParent,
     true,
     standaloneWaveInterval,
     1f,
     0f,
     maximumWaveRange,
     true,
     false,
     out _
 );
    }


    // =====================================================
    // Prepare Wave
    // =====================================================

    private bool PrepareWave(
     BackgroundTile[] tiles,
     GridFrame frame,
     Vector2 areaMin,
     Vector2 areaMax,
     BoardManager boardManager,
     Transform referenceParent,
     bool affectOccupiedTiles,
     float waveInterval,
     float distanceFalloff,
     float minimumStrength,
     float requestedWaveRange,
     bool useLegacySettings,
     bool linked,
     out int waveVersion)
    {
        waveVersion = 0;

        activeTargets.Clear();

        tileTargets.Clear();

        for (int i = 0; i < tiles.Length; i++)
        {
            BackgroundTile tile =
                tiles[i];

            if (tile == null)
            {
                continue;
            }

            Vector2 gridPosition =
                frame.WorldToGrid(
                    tile.transform.position
                );


            // ---------------------------------------------
            // 배틀 보드 아래의 배경 타일 제외
            // ---------------------------------------------

            if (boardManager != null &&
                !affectBackgroundUnderBoard &&
                IsInsideArea(
                    gridPosition,
                    new Vector2(-0.5f, -0.5f),
                    new Vector2(
                        boardManager.Width - 0.5f,
                        boardManager.Height - 0.5f
                    )))
            {
                continue;
            }


            // ---------------------------------------------
            // 보스 점유 영역 제외
            // ---------------------------------------------

            if (!affectOccupiedTiles &&
                IsInsideArea(
                    gridPosition,
                    areaMin - Vector2.one * 0.5f,
                    areaMax + Vector2.one * 0.5f))
            {
                continue;
            }


            // ---------------------------------------------
            // 점유 영역으로부터의 최단 거리
            // ---------------------------------------------

            float dx =
                Mathf.Max(
                    0f,
                    areaMin.x - gridPosition.x,
                    gridPosition.x - areaMax.x
                );

            float dy =
                Mathf.Max(
                    0f,
                    areaMin.y - gridPosition.y,
                    gridPosition.y - areaMax.y
                );

            float distance =
     Mathf.Sqrt(dx * dx + dy * dy);

            float waveDistance =
                affectOccupiedTiles
                    ? distance
                    : Mathf.Max(0f, distance - 1f);


            // ---------------------------------------------
            // 최대 전달 범위
            // ---------------------------------------------

            // <변경부분>
            // 기존 Wave와 신규 Custom Wave의
            // 전달 범위 계산 방식을 분리한다.

            if (useLegacySettings)
            {
                // 기존 Slam Impact 및 EventScene Wave의
                // 전달 범위를 그대로 유지한다.

                if (requestedWaveRange <= 0f)
                {
                    if (distance > 0.0001f)
                    {
                        continue;
                    }
                }
                else if (waveDistance >= requestedWaveRange)
                {
                    continue;
                }
            }
            else
            {
                // 신규 Wave는 배틀 타일과 동일하게
                // Chebyshev Distance를 사용한다.
                //
                // 대각선 인접 타일과 최대 범위의
                // 마지막 타일까지 포함한다.

                float rangeDistance =
                    Mathf.Max(dx, dy);

                // 월드 좌표를 격자 좌표로 변환하는 과정의
                // 부동소수점 오차를 허용한다.

                const float rangeTolerance = 0.0001f;

                if (rangeDistance >
                    requestedWaveRange + rangeTolerance)
                {
                    continue;
                }
            }


            // ---------------------------------------------
            // 공용 거리별 감쇠
            // ---------------------------------------------

            float baseStrength =
                waveDistance <= 0f
                    ? 1f
                    : Mathf.Max(
                        minimumStrength,
                        Mathf.Pow(
                            distanceFalloff,
                            waveDistance
                        )
                    );


            // ---------------------------------------------
            // 배경 전용 감쇠
            // ---------------------------------------------

            // <변경부분>
            // 신규 Custom Wave는 배틀 타일과 동일한
            // 거리별 감쇠 강도를 사용한다.
            //
            // 기존 Wave에서만 배경 전용 감쇠 Curve를
            // 추가로 적용한다.

            float strength = baseStrength;

            if (useLegacySettings)
            {
                float normalizedDistance =
                    requestedWaveRange > 0f
                        ? Mathf.Clamp01(
                            waveDistance /
                            requestedWaveRange
                        )
                        : 0f;

                float backgroundStrength =
                    distanceFalloffCurve != null &&
                    distanceFalloffCurve.length > 0
                        ? Mathf.Clamp01(
                            distanceFalloffCurve.Evaluate(
                                normalizedDistance
                            )
                        )
                        : 1f - normalizedDistance;

                strength =
                    backgroundStrength *
                    baseStrength;
            }

            if (strength <= 0.0001f)
            {
                continue;
            }


            // ---------------------------------------------
            // 타일 등록
            // ---------------------------------------------

            Vector2Int anchor =
                new Vector2Int(
                    tile.X,
                    tile.Y
                );

            if (tileTargets.ContainsKey(anchor))
            {
                continue;
            }

            WaveTarget state =
                AddTarget(
                    tile.transform,
                    waveDistance * waveInterval,
                    strength
                );

            if (state != null)
            {
                tileTargets.Add(
                    anchor,
                    state
                );
            }
        }


        // ---------------------------------------------
        // 장식물 등록
        // ---------------------------------------------

        if (affectDecorations &&
            decorationParent != null)
        {
            Decoration[] decorations =
                decorationParent
                    .GetComponentsInChildren<Decoration>(
                        false
                    );

            for (int i = 0;
                 i < decorations.Length;
                 i++)
            {
                Decoration decoration =
                    decorations[i];

                if (decoration == null)
                {
                    continue;
                }

                Vector2Int anchor =
                    new Vector2Int(
                        decoration.X,
                        decoration.Y
                    );

                if (!tileTargets.TryGetValue(
                        anchor,
                        out WaveTarget tileState))
                {
                    continue;
                }

                // 동일한 기준 타일의
                // 재생 시간과 강도를 그대로 사용한다.

                AddTarget(
                    decoration.transform,
                    tileState.delay,
                    tileState.strength
                );
            }
        }

        if (activeTargets.Count == 0)
        {
            tileTargets.Clear();

            return false;
        }

        heightReference =
            referenceParent;

        linkedPlayback = linked;

        elapsedTime = 0f;

        startFrame = Time.frameCount;

        playbackVersion++;

        if (playbackVersion == 0)
        {
            playbackVersion = 1;
        }

        waveVersion = playbackVersion;

        IsPlaying = true;

        Debug.Log(
            $"[BackgroundImpactWave] 시작 | " +
            $"Tiles: {tileTargets.Count} | " +
            $"Targets: {activeTargets.Count} | " +
            $"Linked: {linkedPlayback}",
            this
        );

        return true;
    }


    // =====================================================
    // Area Check
    // =====================================================

    private static bool IsInsideArea(
        Vector2 position,
        Vector2 min,
        Vector2 max)
    {
        return
            position.x >= min.x &&
            position.x < max.x &&
            position.y >= min.y &&
            position.y < max.y;
    }


    // =====================================================
    // Target Registration
    // =====================================================

    private WaveTarget AddTarget(
        Transform target,
        float delay,
        float strength)
    {
        if (target == null ||
            !target.gameObject.activeInHierarchy)
        {
            return null;
        }

        // 이미 움직이는 타일 또는 장식물의
        // 부모/자식이라면 중복 이동시키지 않는다.

        for (int i = 0;
             i < activeTargets.Count;
             i++)
        {
            Transform existing =
                activeTargets[i].target;

            if (existing == null)
            {
                continue;
            }

            if (target == existing ||
                target.IsChildOf(existing) ||
                existing.IsChildOf(target))
            {
                return null;
            }
        }

        WaveTarget state =
            new WaveTarget
            {
                target = target,

                parent = target.parent,

                originalLocalPosition =
                    target.localPosition,

                lastAppliedLocalPosition =
                    target.localPosition,

                delay = delay,

                strength = strength
            };

        activeTargets.Add(state);

        return state;
    }


    // =====================================================
    // Linked Playback
    // =====================================================

    // <변경부분>
    // BattleTileImpactWave의 elapsedTime을 직접 사용한다.
    //
    // 별도의 시간 누적을 하지 않으므로
    // 배틀 타일과 배경 타일의 재생 시간이 어긋나지 않는다.

    public bool AdvanceLinkedWave(
        int waveVersion,
        float currentTime,
        float duration,
        float waveHeight,
        AnimationCurve bounceCurve)
    {
        if (!IsPlaying ||
            !linkedPlayback ||
            playbackVersion != waveVersion)
        {
            return false;
        }

        return AdvanceWave(
            currentTime,
            duration,
            waveHeight,
            bounceCurve
        );
    }


    // =====================================================
    // Standalone Playback
    // =====================================================

    private void LateUpdate()
    {
        if (!IsPlaying ||
            linkedPlayback)
        {
            return;
        }

        if (Time.frameCount == startFrame)
        {
            return;
        }

        elapsedTime +=
            standaloneUseUnscaledTime
                ? Time.unscaledDeltaTime
                : Time.deltaTime;

        AdvanceWave(
            elapsedTime,
            standaloneBounceDuration,
            standaloneWaveHeight,
            standaloneBounceCurve
        );
    }


    // =====================================================
    // Wave Animation
    // =====================================================

    private bool AdvanceWave(
        float currentTime,
        float duration,
        float waveHeight,
        AnimationCurve bounceCurve)
    {
        if (!enableCapturePreview ||
            !isActiveAndEnabled ||
            backgroundTileParent == null ||
            !backgroundTileParent.gameObject.activeInHierarchy ||
            bounceCurve == null ||
            bounceCurve.length == 0)
        {
            StopAndRestore();

            return false;
        }

        duration =
            Mathf.Max(0.01f, duration);

        for (int i = activeTargets.Count - 1;
             i >= 0;
             i--)
        {
            WaveTarget state =
                activeTargets[i];

            if (!state.IsUnchanged() ||
                !state.target.gameObject.activeInHierarchy)
            {
                state.Restore();

                activeTargets.RemoveAt(i);

                continue;
            }

            float localTime =
                currentTime - state.delay;

            if (localTime < 0f)
            {
                continue;
            }

            if (localTime >= duration)
            {
                state.Restore();

                activeTargets.RemoveAt(i);

                continue;
            }

            float progress =
                Mathf.Clamp01(
                    localTime / duration
                );

            float height =
                bounceCurve.Evaluate(progress) *
                waveHeight *
                heightMultiplier *
                state.strength;

            Vector3 worldOffset =
                heightReference != null
                    ? heightReference.TransformVector(
                        Vector3.up * height
                    )
                    : Vector3.up * height;

            state.ApplyWorldOffset(
                worldOffset
            );
        }

        if (activeTargets.Count == 0)
        {
            StopAndRestore();

            return false;
        }

        return true;
    }


    // =====================================================
    // Restore
    // =====================================================

    public void StopAndRestore()
    {
        for (int i = 0;
             i < activeTargets.Count;
             i++)
        {
            activeTargets[i].Restore();
        }

        activeTargets.Clear();

        tileTargets.Clear();

        heightReference = null;

        elapsedTime = 0f;

        linkedPlayback = false;

        IsPlaying = false;
    }

    public void StopAndRestore(
        int waveVersion)
    {
        if (IsPlaying &&
            playbackVersion == waveVersion)
        {
            StopAndRestore();
        }
    }

    private void OnDisable()
    {
        StopAndRestore();
    }


    // =====================================================
    // Test
    // =====================================================

    [ContextMenu("Play Test Background Wave")]
    private void PlayTestBackgroundWave()
    {
        if (testImpactPoint == null)
        {
            Debug.LogWarning(
                "[BackgroundImpactWave] " +
                "Test Impact Point를 연결하세요.",
                this
            );

            return;
        }

        TryPlayWorldWave(
            testImpactPoint.position,
            testImpactSize
        );
    }

    [ContextMenu("Stop Test Background Wave")]
    private void StopTestBackgroundWave()
    {
        StopAndRestore();
    }
}
