using System.Collections.Generic;
using UnityEngine;

// <변경부분>
// 보스 점유 영역을 기준으로 타일 충격파를 실행한다.
//
// 타일과 해당 타일 위에 있는 기물에
// 동일한 월드 위치 변화량을 적용한다.
//
// 현재 버전은 촬영 및 시각 연출 검증용이다.
// 실제 전투의 이동, 공격, 점유 판정은 변경하지 않는다.
//
// 루트 Transform을 일시적으로 이동하므로
// 전투 행동이 없는 상태에서만 사용한다.

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class BattleTileImpactWave : MonoBehaviour
{
    // =====================================================
    // References
    // =====================================================

    [Header("References")]

    [SerializeField]
    private BoardManager boardManager;

    [SerializeField]
    private PieceManager pieceManager;

    [SerializeField]
    private EventSceneFormationIntroAnimator formationIntro;


    // <변경부분>
    // 배경 타일 및 장식물 충격파 Controller.
    //
    // 연결하지 않으면 기존 배틀 타일 충격파만 실행한다.

    [SerializeField]
    private BackgroundImpactWave backgroundImpactWave;

    [SerializeField]
    private bool affectBackgroundTiles = false;


    // =====================================================
    // Preview Safety
    // =====================================================

    [Header("Capture Preview")]

    // 실제 전투 중 사용하지 않도록 기본값은 OFF.
    [SerializeField]
    private bool enableCapturePreview = false;


    // =====================================================
    // Wave Settings
    // =====================================================

    [Header("Wave Settings")]

    [SerializeField, Min(0f)]
    private float waveHeight = 0.35f;

    [SerializeField, Min(0f)]
    private float waveInterval = 0.065f;

    [SerializeField, Min(0.01f)]
    private float tileBounceDuration = 0.55f;

    [SerializeField, Range(0f, 1f)]
    private float distanceFalloff = 0.85f;

    [SerializeField, Range(0f, 1f)]
    private float minimumStrength = 0.35f;

    [SerializeField]
    private bool affectOccupiedTiles = false;

    [SerializeField]
    private bool affectPieces = true;

    [SerializeField]
    private bool useUnscaledTime = false;


    // =====================================================
    // Bounce Curve
    // =====================================================

    [Header("Bounce Curve")]

    [SerializeField]
    private AnimationCurve bounceCurve =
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
    // Wave Test
    // =====================================================

    [Header("Wave Test")]

    [SerializeField]
    private Vector2Int testTilePosition =
        new Vector2Int(2, 5);

    [SerializeField]
    private Vector2Int testOccupancySize =
        new Vector2Int(3, 3);


    // =====================================================
    // Runtime
    // =====================================================

    private readonly List<TileWaveState> activeTiles =
        new List<TileWaveState>();

    private float elapsedTime;

    private int startFrame;

    private int playbackVersion;


    // <변경부분>
    // 현재 배틀 충격파에서 실행한 배경 충격파만 관리한다.

    private BackgroundImpactWave activeBackgroundWave;

    private int backgroundWaveVersion;


    public bool IsPlaying { get; private set; }


    // =====================================================
    // Transform State
    // =====================================================

    // <변경부분>
    // 원래 위치와 마지막으로 적용한 위치를 저장한다.
    //
    // 외부 시스템이 위치를 변경했다면
    // 이전 좌표를 강제로 덮어쓰지 않는다.

    private sealed class TransformState
    {
        public Transform Target { get; }

        public Transform Parent { get; }

        private readonly Vector3 originalLocalPosition;

        private Vector3 lastAppliedLocalPosition;

        public TransformState(Transform target)
        {
            Target = target;

            Parent = target.parent;

            originalLocalPosition =
                target.localPosition;

            lastAppliedLocalPosition =
                originalLocalPosition;
        }

        public bool IsUnchanged()
        {
            if (Target == null ||
                Target.parent != Parent)
            {
                return false;
            }

            return
                (Target.localPosition -
                 lastAppliedLocalPosition)
                .sqrMagnitude <= 0.00000001f;
        }

        public void ApplyWorldOffset(
            Vector3 worldOffset)
        {
            Vector3 localOffset =
                Parent != null
                    ? Parent.InverseTransformVector(
                        worldOffset
                    )
                    : worldOffset;

            lastAppliedLocalPosition =
                originalLocalPosition +
                localOffset;

            Target.localPosition =
                lastAppliedLocalPosition;
        }

        public void Restore()
        {
            if (!IsUnchanged())
            {
                return;
            }

            Target.localPosition =
                originalLocalPosition;

            lastAppliedLocalPosition =
                originalLocalPosition;
        }
    }


    // =====================================================
    // Tile Wave State
    // =====================================================

    private sealed class TileWaveState
    {
        public Vector2Int gridPosition;

        public Tile tile;

        public Piece piece;

        public TransformState tileState;

        public TransformState pieceState;

        public float delay;

        public float strength;

        public bool finished;
    }


    // =====================================================
    // Preview Validation
    // =====================================================

    private bool CanStartPreview()
    {
        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !enableCapturePreview ||
            IsPlaying)
        {
            return false;
        }

        if (boardManager == null)
        {
            Debug.LogWarning(
                "[TileImpactWave] BoardManager를 연결하세요.",
                this
            );

            return false;
        }

        if (formationIntro != null &&
            (formationIntro.IsPlaying ||
             formationIntro.IsPrepared))
        {
            Debug.LogWarning(
                "[TileImpactWave] 보드 등장 연출이 " +
                "끝난 후 실행하세요.",
                this
            );

            return false;
        }

        if (affectPieces &&
            (pieceManager == null ||
             !pieceManager.IsGridReadyFor(boardManager)))
        {
            Debug.LogWarning(
                "[TileImpactWave] 기물 배열이 " +
                "준비되지 않았습니다.",
                this
            );

            return false;
        }

        return true;
    }


    // =====================================================
    // Resolve Boss Target
    // =====================================================

    // <변경부분>
    // Board Picker에서 사용하는 것과 동일한
    // 보스 영역 계산 규칙을 사용한다.

    public bool TryResolveTarget(
        Vector2Int requestedTile,
        Vector2Int occupancySize,
        out RectInt occupiedArea,
        out Vector3 worldCenter)
    {
        occupiedArea = default;

        worldCenter = Vector3.zero;

        if (!CanStartPreview())
        {
            return false;
        }

        Vector2Int boardSize =
            new Vector2Int(
                boardManager.Width,
                boardManager.Height
            );

        if (!BossBoardPositionUtility.TryResolveArea(
                requestedTile,
                occupancySize,
                boardSize,
                true,
                out occupiedArea))
        {
            Debug.LogWarning(
                "[TileImpactWave] 보스 착지 영역을 " +
                "계산할 수 없습니다.",
                this
            );

            return false;
        }

        return BossBoardPositionUtility.TryGetWorldCenter(
            boardManager,
            occupiedArea,
            out worldCenter
        );
    }


    // =====================================================
    // Play Impact Wave
    // =====================================================

    public bool TryPlayImpactWave(
        RectInt occupiedArea,
        out int waveVersion)
    {
        waveVersion = 0;

        if (!CanStartPreview())
        {
            return false;
        }

        if (occupiedArea.width <= 0 ||
            occupiedArea.height <= 0 ||
            occupiedArea.xMin < 0 ||
            occupiedArea.yMin < 0 ||
            occupiedArea.xMax > boardManager.Width ||
            occupiedArea.yMax > boardManager.Height)
        {
            return false;
        }

        if (bounceCurve == null ||
            bounceCurve.length == 0 ||
            waveHeight <= 0f)
        {
            return false;
        }

        activeTiles.Clear();

        for (int y = 0;
             y < boardManager.Height;
             y++)
        {
            for (int x = 0;
                 x < boardManager.Width;
                 x++)
            {
                Vector2Int position =
                    new Vector2Int(x, y);

                bool isOccupied =
                    occupiedArea.Contains(position);

                if (isOccupied &&
                    !affectOccupiedTiles)
                {
                    continue;
                }

                Tile tile =
                    boardManager.GetTile(x, y);

                if (tile == null ||
                    !tile.gameObject.activeInHierarchy)
                {
                    activeTiles.Clear();

                    Debug.LogWarning(
                        "[TileImpactWave] 사용할 수 없는 " +
                        $"타일이 있습니다: ({x}, {y})",
                        this
                    );

                    return false;
                }

                float distance =
                    BossBoardPositionUtility
                        .GetDistanceToArea(
                            position,
                            occupiedArea
                        );

                // 보스 바로 바깥에 인접한 타일부터
                // Impact 순간에 반응하도록 한다.

                float waveDistance =
                    affectOccupiedTiles
                        ? distance
                        : Mathf.Max(
                            0f,
                            distance - 1f
                        );

                float strength =
                    waveDistance <= 0f
                        ? 1f
                        : Mathf.Max(
                            minimumStrength,
                            Mathf.Pow(
                                distanceFalloff,
                                waveDistance
                            )
                        );

                Piece piece =
                    affectPieces
                        ? pieceManager.GetPieceAt(x, y)
                        : null;

                if (piece != null &&
                    piece.CurrentTile != tile)
                {
                    activeTiles.Clear();

                    Debug.LogWarning(
                        "[TileImpactWave] 기물과 타일의 " +
                        "현재 위치 정보가 일치하지 않습니다.",
                        this
                    );

                    return false;
                }

                // 기물이 타일 자식인 경우 타일의 이동을
                // 이미 상속하므로 중복 이동시키지 않는다.

                TransformState pieceState = null;

                if (piece != null &&
                    !piece.transform.IsChildOf(
                        tile.transform))
                {
                    pieceState =
                        new TransformState(
                            piece.transform
                        );
                }

                activeTiles.Add(
                    new TileWaveState
                    {
                        gridPosition = position,

                        tile = tile,

                        piece = piece,

                        tileState =
                            new TransformState(
                                tile.transform
                            ),

                        pieceState = pieceState,

                        delay =
                            waveDistance *
                            waveInterval,

                        strength = strength,

                        finished = false
                    }
                );
            }
        }

        // <변경부분>
        // 배틀 타일이 아직 움직이지 않은 상태에서
        // 배경 충격파의 대상과 전달 시간을 계산한다.

        activeBackgroundWave = null;

        backgroundWaveVersion = 0;

        if (affectBackgroundTiles &&
            backgroundImpactWave != null)
        {
            if (backgroundImpactWave.TryBeginBoardWave(
                    boardManager,
                    occupiedArea,
                    affectOccupiedTiles,
                    waveInterval,
                    distanceFalloff,
                    minimumStrength,
                    out int newBackgroundVersion))
            {
                activeBackgroundWave =
                    backgroundImpactWave;

                backgroundWaveVersion =
                    newBackgroundVersion;
            }
        }


        // 배틀 타일 또는 배경 타일 중
        // 하나라도 반응할 대상이 있으면 실행한다.

        if (activeTiles.Count == 0 &&
            activeBackgroundWave == null)
        {
            return false;
        }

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
            $"[TileImpactWave] 충격파 시작 | " +
            $"Area: {occupiedArea} | " +
            $"Tiles: {activeTiles.Count}",
            this
        );

        return true;
    }


    // =====================================================
    // Late Update
    // =====================================================

    private void LateUpdate()
    {
        if (!IsPlaying)
        {
            return;
        }

        if (!enableCapturePreview ||
            boardManager == null ||
            (formationIntro != null &&
             (formationIntro.IsPlaying ||
              formationIntro.IsPrepared)) ||
            (affectPieces &&
             (pieceManager == null ||
              !pieceManager.IsGridReadyFor(boardManager))))
        {
            StopAndRestore();

            return;
        }

        // Impact 발생 프레임에는 초기 위치를 유지하고
        // 다음 프레임부터 반동을 진행한다.

        if (Time.frameCount == startFrame)
        {
            return;
        }

        elapsedTime +=
            useUnscaledTime
                ? Time.unscaledDeltaTime
                : Time.deltaTime;

        float duration =
            Mathf.Max(
                0.01f,
                tileBounceDuration
            );

        bool hasPendingTile = false;

        for (int i = 0;
             i < activeTiles.Count;
             i++)
        {
            TileWaveState state =
                activeTiles[i];

            if (state.finished)
            {
                continue;
            }

            if (!IsWaveStateValid(state))
            {
                Debug.LogWarning(
                    "[TileImpactWave] 연출 중 위치 또는 " +
                    "보드 상태가 변경되어 충격파를 종료합니다.",
                    this
                );

                StopAndRestore();

                return;
            }

            float localTime =
                elapsedTime - state.delay;

            if (localTime < 0f)
            {
                hasPendingTile = true;

                continue;
            }

            if (localTime >= duration)
            {
                RestoreTileState(state);

                state.finished = true;

                continue;
            }

            hasPendingTile = true;

            float progress =
                Mathf.Clamp01(
                    localTime / duration
                );

            float localHeight =
                bounceCurve.Evaluate(progress) *
                waveHeight *
                state.strength;

            // <변경부분>
            // 타일 부모의 WorldRoot 확대 상태를 반영한다.
            //
            // 타일과 기물의 부모가 서로 달라도
            // 동일한 World Offset을 적용한다.

            Vector3 worldOffset =
                state.tileState.Parent != null
                    ? state.tileState.Parent.TransformVector(
                        Vector3.up * localHeight
                    )
                    : Vector3.up * localHeight;

            state.tileState.ApplyWorldOffset(
                worldOffset
            );

            if (state.pieceState != null)
            {
                state.pieceState.ApplyWorldOffset(
                    worldOffset
                );
            }
        }

        // <변경부분>
        // 배경 충격파에도 현재 배틀 타일과
        // 동일한 재생 시간, 높이, Bounce Curve를 전달한다.
        //
        // 배틀 타일의 반동이 먼저 종료되더라도
        // 배경 충격파가 끝날 때까지 재생을 유지한다.

        if (activeBackgroundWave != null)
        {
            bool backgroundPlaying =
                activeBackgroundWave.AdvanceLinkedWave(
                    backgroundWaveVersion,
                    elapsedTime,
                    duration,
                    waveHeight,
                    bounceCurve
                );

            if (backgroundPlaying)
            {
                hasPendingTile = true;
            }
            else
            {
                activeBackgroundWave = null;

                backgroundWaveVersion = 0;
            }
        }

        if (!hasPendingTile)
        {
            StopAndRestore();
        }
    }


    // =====================================================
    // Runtime Validation
    // =====================================================

    private bool IsWaveStateValid(
        TileWaveState state)
    {
        if (state.tile == null ||
            !state.tile.gameObject.activeInHierarchy ||
            !state.tileState.IsUnchanged())
        {
            return false;
        }

        if (boardManager.GetTile(
                state.gridPosition.x,
                state.gridPosition.y
            ) != state.tile)
        {
            return false;
        }

        if (!affectPieces)
        {
            return true;
        }

        Piece currentPiece =
            pieceManager.GetPieceAt(
                state.gridPosition.x,
                state.gridPosition.y
            );

        if (currentPiece != state.piece)
        {
            return false;
        }

        if (state.piece == null)
        {
            return state.pieceState == null;
        }

        if (!state.piece.gameObject.activeInHierarchy ||
            state.piece.CurrentTile != state.tile)
        {
            return false;
        }

        return
            state.pieceState == null ||
            state.pieceState.IsUnchanged();
    }


    // =====================================================
    // Restore
    // =====================================================

    private void RestoreTileState(
        TileWaveState state)
    {
        if (state.pieceState != null)
        {
            state.pieceState.Restore();
        }

        state.tileState.Restore();
    }

    public void StopAndRestore()
    {
        for (int i = 0;
             i < activeTiles.Count;
             i++)
        {
            TileWaveState state =
                activeTiles[i];

            if (!state.finished)
            {
                RestoreTileState(state);
            }
        }

        activeTiles.Clear();


        // <변경부분>
        // 현재 배틀 충격파에서 실행한
        // 배경 충격파만 종료한다.
        //
        // 독립적으로 실행한 다른 배경 연출은
        // 건드리지 않는다.

        if (activeBackgroundWave != null &&
            backgroundWaveVersion != 0)
        {
            activeBackgroundWave.StopAndRestore(
                backgroundWaveVersion
            );
        }

        activeBackgroundWave = null;

        backgroundWaveVersion = 0;


        elapsedTime = 0f;

        IsPlaying = false;
    }


    // 특정 Slam에서 시작한 충격파만 종료한다.
    // 다른 연출이 시작한 충격파는 건드리지 않는다.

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

    [ContextMenu("Play Test Impact Wave")]
    private void PlayTestImpactWave()
    {
        if (!TryResolveTarget(
                testTilePosition,
                testOccupancySize,
                out RectInt occupiedArea,
                out Vector3 worldCenter))
        {
            return;
        }

        Debug.Log(
            $"[TileImpactWave] Test Center: " +
            $"{worldCenter}",
            this
        );

        TryPlayImpactWave(
            occupiedArea,
            out _
        );
    }

    [ContextMenu("Stop Test Impact Wave")]
    private void StopTestImpactWave()
    {
        StopAndRestore();
    }
}
