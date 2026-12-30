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


    // <변경부분>
    // 개별 Wave 설정 검증용.
    // 실제 보스의 Move / Slam 설정과는 별도로 관리한다.

    [Header("Custom Wave Test")]

    [SerializeField]
    private BossGroundWaveSettings testCustomWaveSettings =
        new BossGroundWaveSettings();


    // <변경부분>
    // 월드 좌표 기반 Wave 테스트의 중심 위치.
    //
    // 배틀 보드 외부에서도 테스트할 수 있다.

    [Header("World Wave Test")]

    [SerializeField]
    private Transform testWorldWaveCenter;


    // =====================================================
    // Runtime
    // =====================================================

    private readonly List<TileWaveState> activeTiles =
        new List<TileWaveState>();

    private float elapsedTime;

    private int startFrame;

    private int playbackVersion;


    // <변경부분>
    // 현재 재생 중인 Takeoff Wave의 실행 번호.
    //
    // 동일한 도약에서 발생한 Impact만
    // 해당 Takeoff Wave를 교체할 수 있다.

    private int activeTakeoffVersion;


    // <변경부분>
    // ContextMenu를 통한 Wave 교체 테스트용 실행 번호.

    private int testTakeoffVersion;


    // <변경부분>
    // 현재 재생 중인 Wave의 개별 실행 설정.
    //
    // 기존 Inspector 설정을 직접 변경하지 않고
    // Wave마다 독립적인 실행 설정을 사용한다.

    private BossGroundWaveSettings activeWaveSettings;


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


        // <변경부분>
        // 웨이브 도중 생성된 기물 전용 생성자
        //
        // 생성 순간 타일에 적용 중인 높이를 제외하고
        // 웨이브 종료 후 돌아갈 기준 위치를 저장한다.

        public TransformState(
            Transform target,
            Vector3 currentWorldOffset)
        {
            Target = target;

            Parent = target.parent;


            Vector3 localOffset =
                Parent != null
                    ? Parent.InverseTransformVector(
                        currentWorldOffset
                    )
                    : currentWorldOffset;


            originalLocalPosition =
                target.localPosition - localOffset;


            // 현재 적용된 실제 위치는 그대로 유지한다.

            lastAppliedLocalPosition =
                target.localPosition;
        }


        // <변경부분>
        // 원래 위치에서 현재 웨이브에 의해
        // 얼마나 이동했는지 월드 좌표로 반환한다.

        public Vector3 GetCurrentWorldOffset()
        {
            Vector3 localOffset =
                lastAppliedLocalPosition -
                originalLocalPosition;


            return Parent != null
                ? Parent.TransformVector(
                    localOffset
                )
                : localOffset;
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
    // Runtime Wave Settings
    // =====================================================

    // <변경부분>
    // 기존 Inspector 설정을 현재 Wave의 실행 설정으로 변환한다.
    //
    // 기존 Slam Impact 및 ContextMenu 테스트에서
    // 사용하던 설정값을 그대로 유지한다.

    private BossGroundWaveSettings CreateLegacyWaveSettings()
    {
        return new BossGroundWaveSettings
        {
            enableWave = true,

            waveHeight = waveHeight,

            waveInterval = waveInterval,

            bounceDuration = tileBounceDuration,

            maximumWaveRange = float.MaxValue,

            distanceFalloff = distanceFalloff,

            minimumStrength = minimumStrength,

            affectOccupiedTiles = affectOccupiedTiles,

            affectPieces = affectPieces,

            affectBackgroundTiles = affectBackgroundTiles,

            useUnscaledTime = useUnscaledTime,

            bounceCurve = bounceCurve
        };
    }


    // <변경부분>
    // 재생 도중 원본 설정이 변경되더라도
    // 현재 실행 중인 Wave의 설정은 유지한다.

    private BossGroundWaveSettings CreateRuntimeWaveSettings(
        BossGroundWaveSettings source)
    {
        AnimationCurve runtimeCurve =
            new AnimationCurve(
                source.bounceCurve.keys
            );

        runtimeCurve.preWrapMode =
            source.bounceCurve.preWrapMode;

        runtimeCurve.postWrapMode =
            source.bounceCurve.postWrapMode;

        return new BossGroundWaveSettings
        {
            enableWave = source.enableWave,

            waveHeight = source.waveHeight,

            waveInterval = source.waveInterval,

            bounceDuration = source.bounceDuration,

            maximumWaveRange = source.maximumWaveRange,

            distanceFalloff = source.distanceFalloff,

            minimumStrength = source.minimumStrength,

            affectOccupiedTiles = source.affectOccupiedTiles,

            affectPieces = source.affectPieces,

            affectBackgroundTiles = source.affectBackgroundTiles,

            useUnscaledTime = source.useUnscaledTime,

            bounceCurve = runtimeCurve
        };
    }


    // =====================================================
    // Preview Validation
    // =====================================================

    private bool CanStartPreview()
    {
        return CanStartPreview(
            affectPieces
        );
    }


    // <변경부분>
    // 개별 Wave에서 사용하는 기물 반동 설정을 검사한다.

    private bool CanStartPreview(
        bool includePieces,
        bool allowPlayingForValidation = false)
    {
        // <변경부분>
        // Takeoff를 Impact로 교체하기 위한
        // 사전 검증에서만 재생 중 상태를 허용한다.
        //
        // 일반적인 Wave 실행 요청은 기존과 동일하게
        // 중복 실행을 차단한다.

        if (!Application.isPlaying ||
            !isActiveAndEnabled ||
            !enableCapturePreview ||
            (IsPlaying &&
             !allowPlayingForValidation))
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

        if (includePieces &&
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
        // <변경부분>
        // 기존 Slam Impact 및 테스트에서는
        // 기존 Inspector 설정을 그대로 사용한다.

        return TryPlayWaveInternal(
            occupiedArea,
            CreateLegacyWaveSettings(),
            true,
            out waveVersion
        );
    }


    // <변경부분>
    // Takeoff / Impact에서 개별 Wave 설정을 전달한다.

    public bool TryPlayImpactWave(
        RectInt occupiedArea,
        BossGroundWaveSettings settings,
        out int waveVersion)
    {
        return TryPlayWaveInternal(
            occupiedArea,
            settings,
            false,
            out waveVersion
        );
    }


    // =====================================================
    // World Position Wave
    // =====================================================

    // <변경부분>
    // 보스의 현재 지면 월드 위치를 기준으로
    // 개별 설정의 Wave를 실행한다.
    //
    // 보드 내부 및 외부의 점유 영역을 지원한다.

    public bool TryPlayWorldWave(
        Vector3 worldPosition,
        Vector2Int occupancySize,
        BossGroundWaveSettings settings,
        out int waveVersion)
    {
        waveVersion = 0;

        if (settings == null ||
            !settings.IsValid())
        {
            return false;
        }

        // 충격파 진행 중인 타일 위치를 기준으로
        // 잘못된 격자 좌표를 계산하지 않도록
        // 실행 가능 상태를 먼저 검사한다.

        if (!CanStartPreview(
                settings.affectPieces))
        {
            return false;
        }

        if (!BossBoardPositionUtility.TryResolveWorldArea(
                boardManager,
                worldPosition,
                occupancySize,
                out RectInt occupiedArea))
        {
            Debug.LogWarning(
                "[TileImpactWave] 월드 좌표 기반 " +
                "보스 점유 영역 계산 실패",
                this
            );

            return false;
        }

        Debug.Log(
            $"[TileImpactWave] World Wave | " +
            $"Position: {worldPosition} | " +
            $"Area: {occupiedArea}",
            this
        );

        return TryPlayWaveInternal(
            occupiedArea,
            settings,
            false,
            out waveVersion
        );
    }


    // =====================================================
    // Takeoff Wave
    // =====================================================

    // <변경부분>
    // Move 및 Slam의 도약 전용 Wave.
    //
    // 실행에 성공하면 도약 Wave의 번호를 등록한다.
    // 이후 동일한 도약의 Impact에서만 교체할 수 있다.

    public bool TryPlayTakeoffWave(
        Vector3 worldPosition,
        Vector2Int occupancySize,
        BossGroundWaveSettings settings,
        out int waveVersion)
    {
        waveVersion = 0;

        if (!TryPlayWorldWave(
                worldPosition,
                occupancySize,
                settings,
                out int startedVersion))
        {
            return false;
        }

        activeTakeoffVersion =
            startedVersion;

        waveVersion =
            startedVersion;

        Debug.Log(
            $"[TileImpactWave] Takeoff Wave 시작 | " +
            $"Version: {waveVersion}",
            this
        );

        return true;
    }


    // =====================================================
    // Takeoff Replacement
    // =====================================================

    // <변경부분>
    // 동일한 도약에서 발생한 Takeoff Wave만 종료한다.
    //
    // 이미 종료된 상태라면 그대로 Impact 실행을 허용한다.
    // 다른 Wave가 실행 중이라면 교체하지 않는다.

    private bool TryFinishTakeoffForImpact(
        int takeoffVersion)
    {
        if (!IsPlaying)
        {
            return true;
        }

        if (takeoffVersion == 0 ||
            activeTakeoffVersion != takeoffVersion ||
            playbackVersion != takeoffVersion)
        {
            Debug.LogWarning(
                "[TileImpactWave] 다른 Wave가 재생 중이므로 " +
                "Impact 교체를 차단합니다.",
                this
            );

            return false;
        }

        Debug.Log(
            $"[TileImpactWave] Takeoff → Impact 교체 | " +
            $"Version: {takeoffVersion}",
            this
        );

        StopAndRestore(
            takeoffVersion
        );

        return !IsPlaying;
    }


    // =====================================================
    // Board Impact After Takeoff
    // =====================================================

    // <변경부분>
    // Slam 착지 전용.
    //
    // 기존 Inspector의 Slam Impact 설정을 유지한다.
    // Takeoff Wave가 남아 있다면 먼저 복구한다.

    public bool TryPlayBoardImpactAfterTakeoff(
        RectInt occupiedArea,
        int takeoffVersion,
        out int waveVersion)
    {
        waveVersion = 0;

        if (boardManager == null ||
            occupiedArea.width <= 0 ||
            occupiedArea.height <= 0 ||
            occupiedArea.xMin < 0 ||
            occupiedArea.yMin < 0 ||
            occupiedArea.xMax > boardManager.Width ||
            occupiedArea.yMax > boardManager.Height)
        {
            return false;
        }

        BossGroundWaveSettings settings =
            CreateLegacyWaveSettings();

        if (!settings.IsValid() ||
            !CanStartPreview(
                settings.affectPieces,
                true))
        {
            return false;
        }

        if (!TryFinishTakeoffForImpact(
                takeoffVersion))
        {
            return false;
        }

        return TryPlayWaveInternal(
            occupiedArea,
            settings,
            true,
            out waveVersion
        );
    }


    // =====================================================
    // World Impact After Takeoff
    // =====================================================

    // <변경부분>
    // Move 등 월드 좌표 기반 착지 전용.
    //
    // 도약 Wave의 위치를 먼저 복구한 후
    // 안정된 실제 타일 위치로 착지 영역을 계산한다.

    public bool TryPlayWorldImpactAfterTakeoff(
        Vector3 worldPosition,
        Vector2Int occupancySize,
        BossGroundWaveSettings settings,
        int takeoffVersion,
        out int waveVersion)
    {
        waveVersion = 0;

        if (settings == null ||
            !settings.IsValid() ||
            occupancySize.x <= 0 ||
            occupancySize.y <= 0 ||
            float.IsNaN(worldPosition.x) ||
            float.IsNaN(worldPosition.y) ||
            float.IsInfinity(worldPosition.x) ||
            float.IsInfinity(worldPosition.y))
        {
            return false;
        }

        if (!CanStartPreview(
                settings.affectPieces,
                true))
        {
            return false;
        }

        if (!TryFinishTakeoffForImpact(
                takeoffVersion))
        {
            return false;
        }

        return TryPlayWorldWave(
            worldPosition,
            occupancySize,
            settings,
            out waveVersion
        );
    }


    // =====================================================
    // Internal Wave Playback
    // =====================================================

    private bool TryPlayWaveInternal(
        RectInt occupiedArea,
        BossGroundWaveSettings settings,
        bool useLegacySettings,
        out int waveVersion)
    {
        waveVersion = 0;

        if (settings == null ||
            !settings.IsValid())
        {
            return false;
        }

        if (!CanStartPreview(
                settings.affectPieces))
        {
            return false;
        }

        // <변경부분>
        // 점유 크기는 모든 Wave에서 검사한다.

        if (occupiedArea.width <= 0 ||
            occupiedArea.height <= 0)
        {
            return false;
        }

        // 기존 Slam Impact에서는 보드 내부 영역만 허용한다.
        //
        // Custom Wave에서는 보드 외부 영역도 허용한다.
        // 실제 배틀 타일은 기존 보드 순회 범위 안에서만
        // 반응 대상을 수집한다.

        if (useLegacySettings &&
            (occupiedArea.xMin < 0 ||
             occupiedArea.yMin < 0 ||
             occupiedArea.xMax > boardManager.Width ||
             occupiedArea.yMax > boardManager.Height))
        {
            return false;
        }

        // <변경부분>
        // 현재 실행에 사용할 설정을 복제한다.
        // 원본 Inspector 설정은 변경하지 않는다.

        BossGroundWaveSettings runtimeSettings =
            CreateRuntimeWaveSettings(
                settings
            );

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
                    !runtimeSettings.affectOccupiedTiles)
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

                // <변경부분>
                // 신규 Wave의 전달 범위를 계산한다.
                //
                // 범위 계산은 대각선 인접 타일까지 포함하도록
                // Chebyshev Distance를 사용한다.
                //
                // 실제 Wave 전달 시간은 기존 유클리드 거리를
                // 사용하여 자연스럽게 퍼지도록 유지한다.

                int dx = Mathf.Max(
                    0,
                    occupiedArea.xMin - position.x,
                    position.x - (occupiedArea.xMax - 1)
                );

                int dy = Mathf.Max(
                    0,
                    occupiedArea.yMin - position.y,
                    position.y - (occupiedArea.yMax - 1)
                );

                float rangeDistance =
                    Mathf.Max(dx, dy);

                if (!useLegacySettings &&
                    rangeDistance >
                    runtimeSettings.maximumWaveRange)
                {
                    continue;
                }

                // 보스 바로 바깥에 인접한 타일부터
                // Impact 순간에 반응하도록 한다.

                float waveDistance =
                    runtimeSettings.affectOccupiedTiles
                        ? distance
                        : Mathf.Max(
                            0f,
                            distance - 1f
                        );

                float strength =
                    waveDistance <= 0f
                        ? 1f
                        : Mathf.Max(
                            runtimeSettings.minimumStrength,
                            Mathf.Pow(
                                runtimeSettings.distanceFalloff,
                                waveDistance
                            )
                        );

                Piece piece =
                    runtimeSettings.affectPieces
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

                // <변경부분>
                // 밀려나는 기물은 전용 포물선 애니메이션에서
                // 타일 높이를 반영하므로 직접 이동 대상에서 제외한다.

                if (piece != null &&
                    !pieceManager.slamFlying.Contains(piece) &&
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
                            runtimeSettings.waveInterval,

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

        if (runtimeSettings.affectBackgroundTiles &&
            backgroundImpactWave != null)
        {
            // <변경부분>
            // 기존 Slam Impact에서는 배경 Controller의
            // Inspector 범위를 그대로 사용한다.
            //
            // 신규 Wave에서는 개별 설정의 범위를 전달한다.

            int newBackgroundVersion = 0;

            bool backgroundStarted;

            if (useLegacySettings)
            {
                backgroundStarted =
                    backgroundImpactWave.TryBeginBoardWave(
                        boardManager,
                        occupiedArea,
                        runtimeSettings.affectOccupiedTiles,
                        runtimeSettings.waveInterval,
                        runtimeSettings.distanceFalloff,
                        runtimeSettings.minimumStrength,
                        out newBackgroundVersion
                    );
            }
            else
            {
                backgroundStarted =
                    backgroundImpactWave.TryBeginBoardWave(
                        boardManager,
                        occupiedArea,
                        runtimeSettings.affectOccupiedTiles,
                        runtimeSettings.waveInterval,
                        runtimeSettings.distanceFalloff,
                        runtimeSettings.minimumStrength,
                        runtimeSettings.maximumWaveRange,
                        out newBackgroundVersion
                    );
            }

            if (backgroundStarted)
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

        // <변경부분>
        // 실제 Wave 실행이 확정된 경우에만
        // 현재 재생 설정을 등록한다.

        activeWaveSettings =
            runtimeSettings;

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

        // <변경부분>
        // 현재 Wave의 개별 실행 설정을 사용한다.

        if (activeWaveSettings == null ||
            !enableCapturePreview ||
            boardManager == null ||
            (formationIntro != null &&
             (formationIntro.IsPlaying ||
              formationIntro.IsPrepared)) ||
            (activeWaveSettings.affectPieces &&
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
     activeWaveSettings.useUnscaledTime
         ? Time.unscaledDeltaTime
         : Time.deltaTime;

        float duration =
            Mathf.Max(
                0.01f,
                activeWaveSettings.bounceDuration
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
     activeWaveSettings.bounceCurve.Evaluate(
         progress
     ) *
     activeWaveSettings.waveHeight *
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
                    activeWaveSettings.waveHeight,
                    activeWaveSettings.bounceCurve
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
    // Runtime Piece Registration
    // =====================================================

    // <변경부분>
    // 진행 중인 웨이브에 새로 생성된 기물을 등록한다.
    //
    // 보스 소환 도중 타일의 반동 높이가
    // 기물의 영구적인 생성 높이로 남는 것을 방지한다.

    internal void RegisterSpawnedPieceDuringWave(
        Piece spawnedPiece)
    {
        if (!IsPlaying ||
            activeWaveSettings == null ||
            spawnedPiece == null ||
            spawnedPiece.CurrentTile == null)
        {
            return;
        }


        Tile spawnTile =
            spawnedPiece.CurrentTile;


        // 기존 웨이브 목록 재사용
        // 별도의 리스트 생성 및 씬 탐색 없음

        for (int i = 0;
             i < activeTiles.Count;
             i++)
        {
            TileWaveState state =
                activeTiles[i];


            if (state.finished ||
                state.tile != spawnTile ||
                state.tileState == null)
            {
                continue;
            }


            // 타일이 외부 시스템에 의해 변경됐다면
            // 기존 안전장치에 처리를 맡긴다.

            if (!state.tileState.IsUnchanged())
            {
                return;
            }


            // 현재 타일에 적용 중인 웨이브 높이

            Vector3 currentWorldOffset =
                state.tileState.GetCurrentWorldOffset();


            // 기물이 타일의 자식이면
            // 이미 타일 이동을 상속하고 있으므로
            // 추가 위치 보정은 필요하지 않다.

            bool followsTile =
                spawnedPiece.transform.IsChildOf(
                    spawnTile.transform
                );


            // 기물 웨이브가 비활성화된 경우
            // 현재 타일의 반동 높이만 제거한다.

            if (!activeWaveSettings.affectPieces)
            {
                if (!followsTile)
                {
                    spawnedPiece.transform.position -=
                        currentWorldOffset;
                }

                return;
            }


            // 동일한 기물 중복 등록 방지

            if (state.piece == spawnedPiece)
            {
                return;
            }


            // 기존 기물이 있는 타일은 강제로 교체하지 않는다.

            if (state.piece != null ||
                state.pieceState != null)
            {
                return;
            }


            // 새 기물 등록

            state.piece = spawnedPiece;


            if (!followsTile)
            {
                state.pieceState =
                    new TransformState(
                        spawnedPiece.transform,
                        currentWorldOffset
                    );
            }


            return;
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

        // <변경부분>
        // 현재 실행 중인 Wave의 기물 반동 설정을 사용한다.

        if (activeWaveSettings == null)
        {
            return false;
        }

        if (!activeWaveSettings.affectPieces)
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


        // <변경부분>
        // 현재 Wave의 실행 설정을 초기화한다.

        activeWaveSettings = null;


        // <변경부분>
        // 종료한 Takeoff Wave의 실행 번호를 초기화한다.
        //
        // 이전 실행 번호로 새로운 Wave를
        // 교체하지 못하도록 보호한다.

        activeTakeoffVersion = 0;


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

    // <변경부분>
    // 개별 Wave 설정을 사용한 독립 테스트.

    [ContextMenu("Play Test Custom Wave")]
    private void PlayTestCustomWave()
    {
        // <변경부분>
        // Custom Wave 테스트 실행 실패 원인을 확인한다.

        Debug.Log(
            "[TileImpactWave] Custom Wave 테스트 요청",
            this
        );

        if (!Application.isPlaying)
        {
            Debug.LogWarning(
                "[TileImpactWave] Play Mode에서 실행하세요.",
                this
            );

            return;
        }

        if (!isActiveAndEnabled)
        {
            Debug.LogWarning(
                "[TileImpactWave] 컴포넌트가 비활성화되어 있습니다.",
                this
            );

            return;
        }

        if (!enableCapturePreview)
        {
            Debug.LogWarning(
                "[TileImpactWave] Enable Capture Preview가 OFF입니다.",
                this
            );

            return;
        }

        if (IsPlaying)
        {
            Debug.LogWarning(
                "[TileImpactWave] 기존 Wave가 재생 중입니다.",
                this
            );

            return;
        }

        if (testCustomWaveSettings == null)
        {
            Debug.LogWarning(
                "[TileImpactWave] Custom Wave 설정이 없습니다.",
                this
            );

            return;
        }

        if (!testCustomWaveSettings.IsValid())
        {
            Debug.LogWarning(
                "[TileImpactWave] Custom Wave 설정값이 유효하지 않습니다. " +
                "Enable Wave, Height, Duration, Bounce Curve를 확인하세요.",
                this
            );

            return;
        }

        if (!CanStartPreview(
                testCustomWaveSettings.affectPieces))
        {
            Debug.LogWarning(
                "[TileImpactWave] Preview 실행 조건을 충족하지 못했습니다.",
                this
            );

            return;
        }

        Vector2Int boardSize =
            new Vector2Int(
                boardManager.Width,
                boardManager.Height
            );

        if (!BossBoardPositionUtility.TryResolveArea(
                testTilePosition,
                testOccupancySize,
                boardSize,
                true,
                out RectInt occupiedArea))
        {
            Debug.LogWarning(
                "[TileImpactWave] 보스 점유 영역 계산 실패 | " +
                $"Board: {boardSize} | " +
                $"Position: {testTilePosition} | " +
                $"Size: {testOccupancySize}",
                this
            );

            return;
        }

        bool started =
            TryPlayImpactWave(
                occupiedArea,
                testCustomWaveSettings,
                out int waveVersion
            );

        if (!started)
        {
            Debug.LogWarning(
                "[TileImpactWave] Custom Wave 재생 시작 실패",
                this
            );

            return;
        }

        Debug.Log(
            "[TileImpactWave] Custom Wave 재생 성공 | " +
            $"Area: {occupiedArea} | " +
            $"Version: {waveVersion}",
            this
        );
    }


    // <변경부분>
    // 보드 내부 및 외부의 월드 좌표를 기준으로
    // Custom Wave를 독립적으로 테스트한다.

    [ContextMenu("Play Test World Wave")]
    private void PlayTestWorldWave()
    {
        if (testWorldWaveCenter == null)
        {
            Debug.LogWarning(
                "[TileImpactWave] Test World Wave Center를 " +
                "연결하세요.",
                this
            );

            return;
        }

        bool started =
            TryPlayWorldWave(
                testWorldWaveCenter.position,
                testOccupancySize,
                testCustomWaveSettings,
                out int waveVersion
            );

        Debug.Log(
            $"[TileImpactWave] World Wave 테스트 결과 | " +
            $"Started: {started} | " +
            $"Version: {waveVersion}",
            this
        );
    }


    // =====================================================
    // Takeoff / Impact Replacement Test
    // =====================================================

    // <변경부분>
    // 월드 좌표에서 Takeoff Wave를 실행한다.

    [ContextMenu("Play Test Takeoff Wave")]
    private void PlayTestTakeoffWave()
    {
        if (testWorldWaveCenter == null)
        {
            Debug.LogWarning(
                "[TileImpactWave] Test World Wave Center를 " +
                "연결하세요.",
                this
            );

            return;
        }

        if (TryPlayTakeoffWave(
                testWorldWaveCenter.position,
                testOccupancySize,
                testCustomWaveSettings,
                out int startedVersion))
        {
            testTakeoffVersion =
                startedVersion;

            Debug.Log(
                $"[TileImpactWave] 테스트 Takeoff 성공 | " +
                $"Version: {testTakeoffVersion}",
                this
            );
        }
        else
        {
            Debug.LogWarning(
                "[TileImpactWave] 테스트 Takeoff 실행 실패",
                this
            );
        }
    }


    // <변경부분>
    // 테스트 Takeoff Wave를 기존 Slam Impact로 교체한다.
    //
    // 착지 영역은 기존 Test Tile Position을 사용한다.

    [ContextMenu("Play Test Impact After Takeoff")]
    private void PlayTestImpactAfterTakeoff()
    {
        if (boardManager == null)
        {
            Debug.LogWarning(
                "[TileImpactWave] BoardManager를 연결하세요.",
                this
            );

            return;
        }

        Vector2Int boardSize =
            new Vector2Int(
                boardManager.Width,
                boardManager.Height
            );

        // 도약 Wave 진행 중에도 안전하게 사용할 수 있도록
        // 실제 타일 Transform 대신 격자 정보만 사용한다.

        if (!BossBoardPositionUtility.TryResolveArea(
                testTilePosition,
                testOccupancySize,
                boardSize,
                true,
                out RectInt occupiedArea))
        {
            Debug.LogWarning(
                "[TileImpactWave] 테스트 착지 영역 계산 실패",
                this
            );

            return;
        }

        bool started =
            TryPlayBoardImpactAfterTakeoff(
                occupiedArea,
                testTakeoffVersion,
                out int impactVersion
            );

        if (started)
        {
            testTakeoffVersion = 0;
        }

        Debug.Log(
            $"[TileImpactWave] 테스트 Impact 결과 | " +
            $"Started: {started} | " +
            $"Version: {impactVersion}",
            this
        );
    }


    [ContextMenu("Stop Test Impact Wave")]
    private void StopTestImpactWave()
    {
        StopAndRestore();

        testTakeoffVersion = 0;
    }
}
