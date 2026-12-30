using System.Collections;
using UnityEngine;
using UnityEngine.U2D;

// Pixel Perfect 2D Camera Controller
[RequireComponent(typeof(Camera))]
[RequireComponent(typeof(PixelPerfectCamera))]
public class PixelCameraController : MonoBehaviour
{
    // 실제 Orthographic Camera 제어에 사용하는 카메라 컴포넌트.
    private Camera cam;

    [Header("Start Settings")]
    // 시작 시 카메라 위치
    public Vector2 startPosition = Vector2.zero;

    // 시작 시 카메라 Z 위치
    [SerializeField] private float cameraZPosition = -10f;

    [Header("World Zoom")]
    // 확대/축소 대상 월드 루트
    [SerializeField] private Transform worldRoot;

    // 최소 월드 확대 배율
    [SerializeField] private float minWorldScale = 1f;

    // 최대 월드 확대 배율
    [SerializeField] private float maxWorldScale = 2f;

    // 마우스 휠 확대 속도
    [SerializeField] private float mouseZoomSpeed = 0.15f;

    // 모바일 두 손가락 확대 속도
    [SerializeField] private float pinchZoomSpeed = 0.005f;

    // 확대 부드러움 정도
    [SerializeField] private float zoomSmoothSpeed = 10f;

    private float currentWorldScale = 1f;

    private float targetWorldScale = 1f;


    [Header("Battle Start Zoom Animation")]
    [SerializeField] private bool playStartZoomAnimation = true;

    // <변경부분> 시작 확대 연출 전 잠깐 대기할 시간
    [SerializeField] private float startZoomDelay = 0.1f;

    // <변경부분> 배틀 화면이 처음 표시될 때 사용할 시작 배율
    [SerializeField] private float startZoomScale = 1f;

    // <변경부분> 시작 확대 연출이 끝난 뒤 유지할 최종 배율
    [SerializeField] private float startZoomTargetScale = 1.2f;

    // <변경부분> 시작 배율에서 최종 배율까지 확대되는 시간
    [SerializeField] private float startZoomDuration = 0.8f;

    // <변경부분> 시작 확대 속도 곡선
    // 초반에 확대되고 마지막에 부드럽게 멈추도록 설정한다.
    [SerializeField]
    private AnimationCurve startZoomCurve =
        new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 2f),
            new Keyframe(1f, 1f, 0f, 0f)
        );

    // <변경부분> 시작 확대 애니메이션이 진행 중인지 확인한다.
    // 연출 중에는 휠과 핀치 입력이 목표 배율을 바꾸지 않도록 사용한다.
    private bool isPlayingStartZoomAnimation = false;

    // <변경부분>
    // 시작 확대가 실제로 완료되었는지 기록한다.
    // Camera의 Start()가 아직 실행되지 않았다면 false를 유지한다.
    private bool hasCompletedStartZoomAnimation = false;

    // <변경부분>
    // BattleSetupManager가 카메라 시작 확대 완료를 기다릴 때 사용한다.
    // 카메라 설정과 배율은 외부에서 변경하지 않는다.
    public bool IsStartZoomComplete =>
        hasCompletedStartZoomAnimation;

    // <변경부분> 현재 실행 중인 시작 확대 코루틴
    private Coroutine startZoomCoroutine;


    // =====================================================
    // Event Camera Shot
    // =====================================================

    // <변경부분>
    // Standalone Event Scene의 CameraShot Step이
    // 현재 카메라를 직접 제어하고 있는지 여부.
    //
    // CameraShot 진행 중에는 일반 Drag / Wheel / Pinch가
    // 카메라 연출을 덮어쓰지 못하게 한다.
    private bool isPlayingEventCameraShot =
        false;

    // <변경부분>
    // 현재 실행 중인 Event CameraShot Coroutine.
    private Coroutine eventCameraShotCoroutine =
        null;

    // <변경부분>
    // EventSceneSequenceController가
    // Wait For Complete를 판단할 때 사용한다.
    public bool IsEventCameraShotPlaying =>
        isPlayingEventCameraShot;

    // <변경부분>
    // 현재 WorldRoot Zoom 상태를 외부에서 읽기만 할 수 있게 한다.
    // 직접 Set은 제공하지 않는다.
    public float CurrentWorldScale =>
        currentWorldScale;


    // =====================================================
    // Boss Slam Impact Camera
    // 기존 Boss Attack의 Event Camera Shot 방식 재사용
    // =====================================================

    private Coroutine bossSlamCameraRoutine;

    private Transform slamAnchor;

    private Vector3 slamSavedPosition;

    private float slamSavedScale;

    private bool slamSavedLock;


    internal bool IsBossSlamCameraPlaying
    {
        get;
        private set;
    }


    internal bool PlayBossSlamCamera(
        Vector3 impactPosition,
        Vector2 cameraOffset,
        float zoomScale,
        float zoomDuration,
        float zoomHold,
        float restoreHold,
        float restoreDuration,
        PixelHitEffect slowEffect,
        BossLandingFeedbackController.Settings shake)
    {
        if (!isActiveAndEnabled ||
            worldRoot == null ||
            cam == null ||
            IsEventCameraShotPlaying ||
            IsManualCameraInputLocked ||
            isPlayingStartZoomAnimation ||
            isPlayingLastPieceAttackCinematic ||
            IsBossSlamCameraPlaying)
        {
            return false;
        }


        // 기존 Boss Attack과 동일한 카메라 상태 저장

        slamSavedPosition =
            transform.position;

        slamSavedScale =
            CurrentWorldScale;

        slamSavedLock =
            IsManualCameraInputLocked;


        // WorldRoot 확대를 추종하는 임시 기준점

        slamAnchor =
            new GameObject(
                "BossSlamCameraAnchor"
            ).transform;

        slamAnchor.SetParent(
            WorldRoot,
            false
        );

        slamAnchor.position =
            impactPosition;


        IsBossSlamCameraPlaying = true;

        SetManualCameraInputLocked(true);


        // 이미 확대된 상황에서 강제 축소 방지

        float targetZoom =
            Mathf.Max(
                slamSavedScale,
                zoomScale
            );


        bossSlamCameraRoutine =
            StartCoroutine(
                RunBossSlamShot(
                    cameraOffset,
                    targetZoom,
                    zoomDuration,
                    zoomHold,
                    restoreHold,
                    restoreDuration,
                    slowEffect,
                    shake
                )
            );

        return true;
    }


    private IEnumerator RunBossSlamShot(
        Vector2 offset,
        float zoom,
        float duration,
        float hold,
        float restoreHold,
        float restoreDuration,
        PixelHitEffect slow,
        BossLandingFeedbackController.Settings shake)
    {
        bool restored = false;

        try
        {
            // 현재 Impact 프레임에서
            // Capture, Push, Dust, Wave 초기화를
            // 먼저 완료하도록 한다.

            yield return null;


            if (slamAnchor == null ||
                WorldRoot == null)
            {
                yield break;
            }


            Vector3 focus =
                slamAnchor.localPosition;


            // =============================================
            // 기존 Pixel Camera 확대 기능 재사용
            // =============================================

            StartEventCameraShot(
                slamAnchor,
                offset,
                zoom,
                duration
            );


            float elapsed = 0f;


            while (IsEventCameraShotPlaying)
            {
                if (slamAnchor == null ||
                    WorldRoot == null)
                {
                    yield break;
                }

                elapsed +=
                    Time.unscaledDeltaTime;


                // 흔들림 위치 누적 방지

                slamAnchor.localPosition =
                    focus;


                // 기존 화면 흔들림과 카메라 확대가
                // Camera Transform을 동시에 수정하지 않도록
                // 확대 기준점에만 흔들림을 적용한다.

                if (shake.useLandingScreenShake &&
                    shake.shakeStrength > 0f &&
                    elapsed < shake.shakeDuration)
                {
                    float strength =
                        shake.shakeStrength *
                        (1f - elapsed / shake.shakeDuration);

                    slamAnchor.position +=
                        new Vector3(
                            UnityEngine.Random.Range(
                                -strength,
                                strength
                            ),
                            UnityEngine.Random.Range(
                                -strength,
                                strength
                            ),
                            0f
                        );
                }

                yield return null;
            }


            if (slamAnchor == null ||
                WorldRoot == null)
            {
                yield break;
            }


            // 흔들림 이후 정확한 중심점 복구

            if (slamAnchor.localPosition != focus)
            {
                slamAnchor.localPosition =
                    focus;

                StartEventCameraShot(
                    slamAnchor,
                    offset,
                    zoom,
                    0f
                );
            }


            // 기존 보스 공격 확대 후 대기

            if (hold > 0f)
            {
                yield return new WaitForSecondsRealtime(
                    hold
                );
            }


            // 전체 슬로우 종료까지 확대 유지

            while (slow != null &&
                   slow.IsBossSlowPlaying)
            {
                yield return null;
            }


            // 복귀 전 여운

            if (restoreHold > 0f)
            {
                yield return new WaitForSecondsRealtime(
                    restoreHold
                );
            }


            if (slamAnchor == null)
            {
                yield break;
            }


            // =============================================
            // 기존 Boss Attack Camera Restore 방식
            // =============================================

            // 원래 카메라 위치는 고정 월드 좌표이므로
            // WorldRoot 확대 배율의 영향을 제거한다.

            slamAnchor.SetParent(
                null,
                true
            );

            slamAnchor.position =
                slamSavedPosition;


            StartEventCameraShot(
                slamAnchor,
                Vector2.zero,
                slamSavedScale,
                restoreDuration
            );


            while (IsEventCameraShotPlaying)
            {
                yield return null;
            }


            restored = true;
        }
        finally
        {
            FinishBossSlamShot(restored);
        }
    }


    // =====================================================
    // Boss Slam Camera Cleanup
    // =====================================================

    private void FinishBossSlamShot(
        bool restored)
    {
        if (!IsBossSlamCameraPlaying)
        {
            return;
        }


        IsBossSlamCameraPlaying = false;

        bossSlamCameraRoutine = null;


        // 연출 중단 시 기존 카메라 상태 즉시 복구

        if (!restored &&
            WorldRoot != null)
        {
            if (slamAnchor == null)
            {
                slamAnchor =
                    new GameObject(
                        "BossSlamRestore"
                    ).transform;
            }


            slamAnchor.SetParent(
                null,
                true
            );

            slamAnchor.position =
                slamSavedPosition;


            StartEventCameraShot(
                slamAnchor,
                Vector2.zero,
                slamSavedScale,
                0f
            );
        }


        SetManualCameraInputLocked(
            slamSavedLock
        );


        if (slamAnchor != null)
        {
            Destroy(
                slamAnchor.gameObject
            );
        }

        slamAnchor = null;
    }


    private void StopBossSlamCamera()
    {
        if (bossSlamCameraRoutine != null)
        {
            StopCoroutine(
                bossSlamCameraRoutine
            );
        }

        FinishBossSlamShot(false);
    }

    // <변경부분>
    // 최대 Zoom Out 기준 Scale을
    // 환경 연출 시스템에서 읽을 수 있게 한다.
    //
    // 반딧불 Spawn / 이동 영역이
    // 현재 확대 화면이 아니라 최대 Zoom Out 영역을
    // 기준으로 계산할 때 사용한다.
    public float MinWorldScale =>
        minWorldScale;

    // <변경부분>
    // WorldRoot의 실제 Pivot 위치까지 고려하여
    // 최대 Zoom Out 영역을 계산할 수 있게
    // 읽기 전용으로 공개한다.
    public Transform WorldRoot =>
        worldRoot;


    // <변경부분>
    // Standalone Event Scene에서는 플레이어가
    // Camera Drag / Wheel Zoom / Pinch Zoom을 직접 사용할 수 없도록 한다.
    //
    // CameraShot / ScreenShake 같은 연출용 Camera 제어는
    // 이 Lock의 영향을 받지 않는다.
    private bool isManualCameraInputLocked =
        false;

    public bool IsManualCameraInputLocked =>
        isManualCameraInputLocked;


    // <변경부분>
    // EventSceneSequenceController가 Event Scene의 생명주기에 맞춰
    // 수동 Camera 입력을 잠그거나 해제할 때 사용한다.
    public void SetManualCameraInputLocked(
        bool isLocked)
    {
        isManualCameraInputLocked =
            isLocked;

        // 잠금 직전에 남아 있던 Zoom 목표값 때문에
        // Event Scene 진입 후에도 Scale이 계속 움직이지 않도록
        // 현재 Scale에서 목표값을 고정한다.
        targetWorldScale =
            currentWorldScale;

        // 이전 Scene에서 시작된 Drag / Touch 상태가
        // Event Scene으로 이어지지 않도록 입력 상태도 초기화한다.
        ResetPCDragState();
        ResetMobileGestureState();
    }


    [Header("Piece Selection Focus")]
    // <변경부분> 기물을 클릭했을 때 카메라 중심을 기물 위치로 이동할지 여부
    [SerializeField]
    private bool focusCameraOnPieceSelection =
        true;

    // <변경부분> 기물 선택 위치까지 카메라가 이동하는 시간
    [SerializeField, Min(0f)]
    private float pieceFocusMoveDuration =
        0.22f;

    // <변경부분> 기물 중심에서 카메라를 보정할 월드 좌표 오프셋
    [SerializeField]
    private Vector2 pieceFocusWorldOffset =
        Vector2.zero;

    // <변경부분> 현재 실행 중인 기물 선택 포커스 코루틴
    private Coroutine pieceFocusCoroutine;

    [Header("Moving Tile Follow")]
    // <변경부분> 선택한 기물이 이동·공격할 때
    // 기물 Transform 대신 목표 타일 중심으로 카메라를 이동할지 여부
    [SerializeField]
    private bool followTargetTileWhileMoving =
      true;

    // <변경부분> 목표 타일 중심까지 카메라가 이동하는 시간
    [SerializeField, Min(0f)]
    private float movingTileFollowDuration =
        0.22f;

    // <변경부분> 이동·공격 중 목표 타일 중심에 적용할 월드 좌표 오프셋
    [SerializeField]
    private Vector2 movingTileFollowWorldOffset =
        Vector2.zero;

    // <변경부분> 현재 실행 중인 목표 타일 이동 코루틴
    private Coroutine movingTileFollowCoroutine;

    // <변경부분> 이동 종료 시 유지할 마지막 목표 타일
    private Transform movingTileFollowTarget;

    [Header("Last Piece Attack Cinematic")]
    [SerializeField]
    private bool useLastPieceAttackCinematic =
        true;

    // <변경부분> 공격 지점으로 빠르게 카메라가 이동하는 시간
    [SerializeField, Min(0f)]
    private float lastPieceFocusMoveDuration =
        0.16f;

    // <변경부분> 마지막 공격에서 사용할 WorldRoot 고정 확대 배율
    [SerializeField, Min(0.01f)]
    private float lastPieceAttackWorldScale =
        1.65f;

    // <변경부분> 공격 시작과 동시에 현재 배율에서
    // 고정 확대 배율까지 변화하는 시간
    [SerializeField, Min(0f)]
    private float lastPieceAttackZoomDuration =
        0.28f;

    // <변경부분> 마지막 공격 중 적용할 슬로우 모션 배율
    [SerializeField, Range(0.01f, 1f)]
    private float lastPieceAttackTimeScale =
        0.25f;

    // <변경부분> 공격 종료 후 이전 위치와 줌으로 복귀하는 시간
    [SerializeField, Min(0f)]
    private float lastPieceAttackRestoreDuration =
        0.35f;

    // <변경부분> 마지막 공격 연출 중 사용자 드래그와 줌 입력을 잠근다.
    private bool isPlayingLastPieceAttackCinematic =
        false;

    // <변경부분> 마지막 공격 중 확대를 진행하는 코루틴
    private Coroutine lastPieceAttackZoomCoroutine;

    // <변경부분> 마지막 공격 시작 전 카메라 상태 저장
    private Vector3 savedCameraPositionBeforeCinematic;

    private float savedWorldScaleBeforeCinematic =
        1f;

    private float savedTargetWorldScaleBeforeCinematic =
        1f;

    private float savedTimeScaleBeforeCinematic =
        1f;

    private float savedFixedDeltaTimeBeforeCinematic =
        0.02f;

    // <변경부분> 연출 중 대상이 제거돼도
    // 마지막 공격 위치를 유지하기 위한 값
    private Transform lastPieceAttackTarget;

    private Vector3 lastPieceAttackTargetWorldPosition;

    [Header("Move Sensitivity")]
    // <변경부분> PC 마우스 드래그 이동 감도
    // 모바일 감도와 별도로 관리한다.
    public float mouseDragSpeed =
    0.3f;

    // <변경부분> 모바일 터치 드래그 이동 감도
    // PC 감도와 별도로 관리한다.
    public float touchDragSpeed =
        0.01f;

    [Header("PC Left Drag")]
    // <변경부분> 좌클릭 후 실제 카메라 Drag로 확정하기 위해
    // 마우스가 이동해야 하는 최소 화면 픽셀 거리.
    //
    // 단순 클릭 중 발생하는 미세한 마우스 흔들림으로
    // 카메라가 움직이는 것을 방지한다.
    [SerializeField, Min(0f)]
    private float pcDragStartThresholdPixels =
        8f;

    // <변경부분> 현재 좌클릭이
    // 카메라 Drag를 시작할 수 있는 영역에서 시작되었는지 여부.
    private bool isPCDragCandidate =
        false;

    // <변경부분> Drag Threshold를 넘어
    // 실제 카메라 이동 상태로 확정되었는지 여부.
    private bool isPCDragging =
        false;

    // <변경부분> 좌클릭을 처음 누른 화면 좌표.
    // Drag Threshold 계산에 사용한다.
    private Vector2 pcDragStartScreenPosition;

    // <변경부분> PC 좌클릭을 처음 눌렀던 Battle Tile.
    //
    // Mouse Up까지 Drag로 전환되지 않았고,
    // 눌렀던 Tile과 뗀 Tile이 동일할 때만
    // 실제 Battle Click으로 확정한다.
    private Tile pcPressedTile =
        null;


    [Header("Mobile Touch Input")]

    // <변경부분> 한 손가락 Tap과 Camera Drag를 구분하는 최소 화면 픽셀 거리.
    // PC보다 손가락 입력 오차가 크므로 기본값을 더 크게 사용한다.
    [SerializeField, Min(0f)]
    private float mobileDragStartThresholdPixels =
        24f;

    // <변경부분> 현재 한 손가락 입력이
    // Tap / Drag 판정 후보인지 여부.
    private bool isMobileSingleTouchCandidate =
        false;

    // <변경부분> 현재 한 손가락 입력이 Threshold를 넘어
    // 실제 Camera Drag로 확정되었는지 여부.
    private bool isMobileDragging =
        false;

    // <변경부분> 현재 두 손가락 Pinch가
    // 입력을 소유하고 있는지 여부.
    private bool isMobilePinchActive =
        false;

    // <변경부분> Pinch 시작 시
    // 두 손가락 모두 Battle World에서 시작했는지 저장한다.
    //
    // UI에서 시작한 손가락이 하나라도 있으면
    // 해당 Pinch는 World Zoom을 수행하지 않는다.
    private bool isMobilePinchAllowed =
        false;

    // <변경부분> Pinch 또는 UI Touch가 시작된 뒤
    // 모든 손가락이 화면에서 떨어질 때까지
    // 새 1 Finger Gesture를 시작하지 않는다.
    //
    // 특히 2 Finger -> 1 Finger 전환 직후
    // 남은 손가락 때문에 Camera가 튀는 현상을 방지한다.
    private bool waitForAllMobileTouchesReleased =
        false;

    // <변경부분> 현재 한 손가락 Gesture를 소유한 Finger ID.
    private int mobilePrimaryFingerId =
        -1;

    // <변경부분> 한 손가락을 처음 누른 화면 좌표.
    private Vector2 mobileDragStartScreenPosition;

    // <변경부분> 모바일 Tap으로 끝났을 경우를 대비해
    // 최초로 누른 Battle Tile을 저장한다.
    private Tile mobilePressedTile =
        null;


    // <변경부분>
    // 현재 World Scale이 최대 Zoom Out 상태인지
    // 판정할 때 사용하는 작은 허용 오차값.
    //
    // 최대 Zoom Out에서는 전체 탐색 영역이 이미 화면에 보이므로
    // Camera 수동 이동을 허용하지 않는다.
    [SerializeField, HideInInspector]
    private float minZoomMoveThreshold =
        0.01f;

    // <변경부분>
    // 최대 Zoom Out 상태의 Camera 기준 위치.
    //
    // Zoom In 시에도 이 위치를 중심으로
    // 최대 Zoom Out에서 보였던 전체 영역 안에서만 이동한다.
    private Vector3 baseCameraPosition;

    // <변경부분> 현재 실제 Camera 이동이 가능한 상태인지 반환한다.
    //
    // Click 판정 자체와 Camera 이동 가능 여부는 분리한다.
    // 최소 Zoom 상태에서도 기물/Tile Click은 정상 처리되고,
    // Drag했을 때 Camera 이동만 발생하지 않는다.
    public bool CanUseManualDrag
    {
        get
        {
            // <변경부분>
            // Event CameraShot 연출 중에도
            // 사용자의 Drag가 카메라 이동을 덮어쓰지 못하게 한다.
            // <변경부분>
            // Event Scene 전체 수동 Camera Lock도 함께 확인한다.
            if (isManualCameraInputLocked ||
                isPlayingStartZoomAnimation ||
                isPlayingLastPieceAttackCinematic ||
                isPlayingEventCameraShot)
            {
                return false;
            }

            if (BattleManager.Instance != null &&
                BattleManager.Instance
                    .CanUseManualCameraDrag ==
                false)
            {
                return false;
            }

            return
                CanMoveCameraByZoom();
        }
    }

    [Header("Camera Bounds")]
    // <변경부분>
    // 이전 Camera Bounds 방식의 Serialized 데이터 보호용.
    //
    // 실제 Camera 이동 범위 계산에는 더 이상 사용하지 않는다.
    // 삭제하지 않고 숨겨 두어 기존 Scene / Prefab 데이터는 보존한다.
    [HideInInspector]
    public Vector2 minBounds;

    [HideInInspector]
    public Vector2 maxBounds;


    // 마지막 적 공격 시네마틱 도중
    // Scene 전환 또는 GameObject 비활성화가 발생해도
    // 느려진 Time.timeScale이 다음 상태까지 남지 않도록 복구한다.
    private void OnDisable()
    {
        // 슬램 확대 도중 전투 종료 및 씬 전환 시 복구

        StopBossSlamCamera();


        // <변경부분> Scene 전환 / Camera 비활성화 시
        // PC Click / Drag 입력 상태를 초기화한다.
        ResetPCDragState();

        // <변경부분> 모바일 Tap / Drag / Pinch 상태도
        // 다음 활성화까지 남지 않도록 함께 초기화한다.
        ResetMobileGestureState();

        // <변경부분>
        // Scene 전환 / Camera 비활성화 중 Event CameraShot이 남지 않도록
        // Coroutine과 Runtime 상태를 즉시 정리한다.
        StopEventCameraShotImmediately();

        // 마지막 적 공격 Cinematic 도중 종료되었을 경우
        // TimeScale과 카메라 상태를 즉시 복원한다.
        RestoreLastPieceAttackCinematicImmediately();
    }


    private void Start()
    {
        // 실제 화면 제어에 사용할 Camera를 가져온다.
        cam = GetComponent<Camera>();

        // 카메라를 Orthographic 모드로 설정한다.
        cam.orthographic = true;

        // 시작 위치 적용
        transform.position = new Vector3(
            startPosition.x,
            startPosition.y,
            cameraZPosition
        );

        // 최소 줌 기준 카메라 위치 저장
        baseCameraPosition = transform.position;

        if (playStartZoomAnimation)
        {
            // <변경부분> 시작 확대 연출을 사용할 때는
            // WorldRoot를 시작 배율로 먼저 표시한다.
            currentWorldScale =
                Mathf.Clamp(
                    startZoomScale,
                    minWorldScale,
                    maxWorldScale
                );

            targetWorldScale =
                currentWorldScale;

            ApplyWorldZoom();
            ClampCameraByZoom();

            startZoomCoroutine =
                StartCoroutine(
                    PlayStartZoomAnimationRoutine()
                );

            return;
        }

        // 시작 연출을 사용하지 않으면 기존 최소 줌으로 초기화
        currentWorldScale =
            minWorldScale;

        targetWorldScale =
            minWorldScale;

        ApplyWorldZoom();

        // 시작 시 최소 줌 위치로 고정
        ClampCameraByZoom();

        // <변경부분>
        // 시작 확대 기능이 OFF여도 카메라 초기화가 완료된 뒤
        // BattleScene 등장 연출이 시작되도록 한다.
        hasCompletedStartZoomAnimation = true;
    }

    // <변경부분> 배틀 시작 시 WorldRoot를
    // 시작 배율에서 X/Y 1.2까지 부드럽게 확대한다.
    //
    // 연출 종료 시 currentWorldScale과 targetWorldScale을
    // 모두 최종 배율로 저장하므로 다음 프레임에
    // 기존 최소 배율로 되돌아가지 않는다.
    private IEnumerator PlayStartZoomAnimationRoutine()
    {
        isPlayingStartZoomAnimation =
            true;

        if (startZoomDelay > 0f)
        {
            yield return new WaitForSeconds(
                startZoomDelay
            );
        }

        float animationStartScale =
            Mathf.Clamp(
                startZoomScale,
                minWorldScale,
                maxWorldScale
            );

        float animationTargetScale =
            Mathf.Clamp(
                startZoomTargetScale,
                minWorldScale,
                maxWorldScale
            );

        currentWorldScale =
            animationStartScale;

        targetWorldScale =
            animationStartScale;

        ApplyWorldZoom();

        float safeDuration =
            Mathf.Max(
                0f,
                startZoomDuration
            );

        if (safeDuration <= 0f)
        {
            currentWorldScale =
                animationTargetScale;

            targetWorldScale =
                animationTargetScale;

            ApplyWorldZoom();

            isPlayingStartZoomAnimation =
                false;

            // <변경부분>
            // 즉시 확대가 끝난 경우에도 완료 상태를 기록한다.
            hasCompletedStartZoomAnimation = true;

            startZoomCoroutine =
                null;

            yield break;
        }

        float elapsedTime =
            0f;

        while (elapsedTime <
               safeDuration)
        {
            elapsedTime +=
                Time.deltaTime;

            float normalizedTime =
                Mathf.Clamp01(
                    elapsedTime /
                    safeDuration
                );

            float curvedTime =
                startZoomCurve == null
                    ? Mathf.SmoothStep(
                        0f,
                        1f,
                        normalizedTime
                    )
                    : startZoomCurve.Evaluate(
                        normalizedTime
                    );

            currentWorldScale =
                Mathf.LerpUnclamped(
                    animationStartScale,
                    animationTargetScale,
                    curvedTime
                );

            // 연출 도중에도 내부 목표 배율을 현재 값으로 맞춰
            // 다른 처리에서 이전 배율을 다시 사용하지 않도록 한다.
            targetWorldScale =
                currentWorldScale;

            ApplyWorldZoom();
            ClampCameraByZoom();

            yield return null;
        }

        // <변경부분> 연출이 끝난 후 최종 배율을
        // 현재 배율과 목표 배율 양쪽에 모두 저장한다.
        //
        // 이후 UpdateWorldZoom()이 실행돼도
        // 1.2에서 1.0으로 되돌아가지 않는다.
        currentWorldScale =
            animationTargetScale;

        targetWorldScale =
            animationTargetScale;

        ApplyWorldZoom();
        ClampCameraByZoom();

        isPlayingStartZoomAnimation =
            false;

        // <변경부분>
        // 기존 카메라 확대가 최종 배율에 도달한 뒤
        // BattleScene 보드 등장 연출이 시작될 수 있도록 알린다.
        hasCompletedStartZoomAnimation = true;

        startZoomCoroutine =
            null;
    }

    // =====================================================
    // Event Camera Shot
    // =====================================================

    // <변경부분>
    // Standalone Event Scene의 CameraShot을 시작한다.
    //
    // targetTransform:
    // - BackgroundTile Transform
    // - EventSceneActor Transform
    //
    // worldOffset:
    // 타깃 중심에서 카메라를 추가로 보정할 World Offset.
    //
    // requestedWorldScale:
    // WorldRoot Scale 기반 Zoom 목표값.
    //
    // duration:
    // 현재 Camera / Zoom 상태에서 목표 Shot까지 이동하는 시간.
    public void StartEventCameraShot(
    Transform targetTransform,
    Vector2 worldOffset,
    float requestedWorldScale,
    float duration)
    {
        if (targetTransform == null)
        {
            Debug.LogWarning(
                "Event CameraShot 시작 실패: " +
                "Target Transform이 null입니다."
            );

            return;
        }

        // <변경부분>
        // 슬램 연출 중 외부 Event Camera Shot이 시작되면
        // 기존 슬램 카메라 상태를 먼저 정리한다.

        if (IsBossSlamCameraPlaying &&
            targetTransform != slamAnchor)
        {
            StopBossSlamCamera();
        }


        // <변경부분>
        // 이전 CameraShot이 아직 진행 중이었다면
        // 현재 Camera / Zoom 상태를 유지한 채 새 Shot으로 교체한다.
        StopEventCameraShotImmediately();

        // Battle Start Zoom과 동시에 WorldRoot Scale을
        // 제어하지 않도록 기존 Coroutine을 정리한다.
        if (startZoomCoroutine != null)
        {
            StopCoroutine(
                startZoomCoroutine
            );

            startZoomCoroutine =
                null;
        }

        isPlayingStartZoomAnimation =
            false;

        // 기존 Piece Focus가 진행 중이라면
        // Event CameraShot이 Camera 제어권을 가져간다.
        if (pieceFocusCoroutine != null)
        {
            StopCoroutine(
                pieceFocusCoroutine
            );

            pieceFocusCoroutine =
                null;
        }

        // 이동 중 Tile Follow도 함께 정리한다.
        if (movingTileFollowCoroutine != null)
        {
            StopCoroutine(
                movingTileFollowCoroutine
            );

            movingTileFollowCoroutine =
                null;
        }

        movingTileFollowTarget =
            null;

        // Battle Cinematic이 진행 중이었다면
        // 먼저 정상 상태로 복구한다.
        if (isPlayingLastPieceAttackCinematic)
        {
            RestoreLastPieceAttackCinematicImmediately();
        }

        float safeTargetScale =
            Mathf.Clamp(
                requestedWorldScale,
                minWorldScale,
                maxWorldScale
            );

        float safeDuration =
            Mathf.Max(
                0f,
                duration
            );

        // <변경부분>
        // Duration 0이면 즉시:
        //
        // 1. Zoom 적용
        // 2. Target의 최종 World Position 확인
        // 3. 해당 Target을 화면 정중앙으로 이동
        //
        // Event CameraShot에서는 Battle Camera Bounds를 적용하지 않는다.
        if (safeDuration <= 0f)
        {
            currentWorldScale =
                safeTargetScale;

            targetWorldScale =
                safeTargetScale;

            ApplyWorldZoom();

            Vector3 targetWorldPosition =
                targetTransform.position;

            transform.position =
                new Vector3(
                    targetWorldPosition.x +
                        worldOffset.x,
                    targetWorldPosition.y +
                        worldOffset.y,
                    cameraZPosition
                );

            isPlayingEventCameraShot =
                false;

            eventCameraShotCoroutine =
                null;

            return;
        }

        isPlayingEventCameraShot =
            true;

        eventCameraShotCoroutine =
            StartCoroutine(
                PlayEventCameraShotRoutine(
                    targetTransform,
                    worldOffset,
                    safeTargetScale,
                    safeDuration
                )
            );
    }


    // <변경부분>
    // Camera 위치와 WorldRoot Zoom을 같은 시간축에서 보간한다.
    //
    // Target이 Actor일 경우 CameraShot 도중 Actor가 제거되어도
    // 마지막으로 확인한 World Position을 유지하여
    // Coroutine이 오류 없이 끝까지 진행된다.
    private IEnumerator PlayEventCameraShotRoutine(
     Transform targetTransform,
     Vector2 worldOffset,
     float finalWorldScale,
     float duration)
    {
        // <변경부분>
        // CameraShot은 항상 현재 Camera 위치에서 시작한다.
        Vector3 startCameraPosition =
            transform.position;

        float startWorldScale =
            currentWorldScale;

        Vector3 lastTargetWorldPosition =
            targetTransform != null
                ? targetTransform.position
                : Vector3.zero;

        float elapsedTime =
            0f;

        while (elapsedTime < duration &&
               isPlayingEventCameraShot)
        {
            elapsedTime +=
                Time.unscaledDeltaTime;

            float normalizedTime =
                duration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime /
                        duration
                    );

            float smoothTime =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    normalizedTime
                );

            // <변경부분>
            // Camera 이동과 동시에 Zoom도 보간한다.
            currentWorldScale =
                Mathf.Lerp(
                    startWorldScale,
                    finalWorldScale,
                    smoothTime
                );

            targetWorldScale =
                currentWorldScale;

            ApplyWorldZoom();

            // <변경부분>
            // WorldRoot Scale이 변경되면 그 자식인
            // BackgroundTile / Actor의 실제 World Position도 달라질 수 있다.
            //
            // 따라서 Zoom을 적용한 뒤 매 Frame 실제 Target 위치를 다시 읽는다.
            if (targetTransform != null)
            {
                lastTargetWorldPosition =
                    targetTransform.position;
            }

            // <변경부분>
            // Event CameraShot은 Battle용 Camera Bounds를 사용하지 않는다.
            //
            // 선택한 BackgroundTile 또는 Actor가
            // 실제 화면 정중앙에 오도록 Target World Position을
            // Camera Position으로 직접 사용한다.
            Vector3 targetCameraPosition =
                new Vector3(
                    lastTargetWorldPosition.x +
                        worldOffset.x,
                    lastTargetWorldPosition.y +
                        worldOffset.y,
                    cameraZPosition
                );

            // <변경부분>
            // 현재 Camera 위치 → Target 중심으로 부드럽게 이동한다.
            transform.position =
                Vector3.Lerp(
                    startCameraPosition,
                    targetCameraPosition,
                    smoothTime
                );

            yield return null;
        }

        // <변경부분>
        // 정상 완료 시 Target을 정확히 화면 중앙에 고정한다.
        if (isPlayingEventCameraShot)
        {
            currentWorldScale =
                finalWorldScale;

            targetWorldScale =
                finalWorldScale;

            ApplyWorldZoom();

            if (targetTransform != null)
            {
                lastTargetWorldPosition =
                    targetTransform.position;
            }

            transform.position =
                new Vector3(
                    lastTargetWorldPosition.x +
                        worldOffset.x,
                    lastTargetWorldPosition.y +
                        worldOffset.y,
                    cameraZPosition
                );
        }

        isPlayingEventCameraShot =
            false;

        eventCameraShotCoroutine =
            null;
    }


    // <변경부분>
    // 현재 진행 중인 Event CameraShot을 즉시 정지한다.
    //
    // 이전 위치로 되돌리지 않고,
    // 중지된 순간의 Camera / WorldRoot 상태를 그대로 유지한다.
    //
    // 이를 통해:
    // - 연속 CameraShot
    // - CameraShot → ScreenShake
    // - Sequence 강제 종료
    //
    // 에서 갑작스러운 Camera 복귀가 발생하지 않는다.
    public void StopEventCameraShotImmediately()
    {
        if (eventCameraShotCoroutine != null)
        {
            StopCoroutine(
                eventCameraShotCoroutine
            );

            eventCameraShotCoroutine =
                null;
        }

        isPlayingEventCameraShot =
            false;

        // 일반 Zoom Update가 이전 목표값으로 되돌아가지 않도록
        // 현재 Scale을 새로운 목표값으로 확정한다.
        targetWorldScale =
            currentWorldScale;

        ApplyWorldZoom();
    }

    private void Update()
    {
        // 시작 확대 애니메이션 중에는
        // 해당 Coroutine이 WorldRoot 배율을 직접 제어한다.
        //
        // 일반 사용자 Zoom / Drag 처리를 함께 실행하지 않는다.
        if (isPlayingStartZoomAnimation)
        {
            ClampCameraByZoom();
            return;
        }

        // 마지막 Enemy 공격 시네마틱 중에는
        // 전용 Coroutine이 카메라 위치와 Zoom을 직접 제어한다.
        //
        // 따라서 일반 사용자 입력은 받지 않는다.
        if (isPlayingLastPieceAttackCinematic)
        {
            return;
        }

        // <변경부분>
        // Event CameraShot 진행 중에는 전용 Coroutine이
        // Camera Transform과 WorldRoot Scale을 직접 제어한다.
        //
        // 일반 Drag / Zoom / Clamp가 같은 프레임에 값을 덮어쓰지 않도록
        // Update의 나머지 Camera 입력 처리를 중단한다.
        if (isPlayingEventCameraShot)
        {
            return;
        }

        // <변경부분>
        // Standalone Event Scene에서는 플레이어의
        // Drag / Wheel / Pinch 입력을 전부 차단한다.
        //
        // 여기서는 ClampCameraByZoom()도 호출하지 않는다.
        // ScreenShake 같은 연출이 Camera Transform을 직접 움직일 때
        // 같은 프레임에 위치를 덮어쓰지 않도록 하기 위함이다.
        //
        // CameraShot은 위에서 별도로 처리되므로 정상 동작한다.
        if (isManualCameraInputLocked)
        {
            return;
        }

        // 기물 이동 / 공격 / 흡수 / 고유스킬 등
        // Battle 행동 연출이 진행 중인지 확인한다.
        //
        // 전투 기물 이동은 현재 Tile의 World Position을 기준으로
        // 목표 위치를 계산하기 때문에,
        // 이동 도중 WorldRoot Scale이 바뀌면
        // 저장된 목표 위치와 실제 Tile 위치가 어긋날 수 있다.
        // <변경부분>
        // 일반 기물 행동 및 보스 이동 / 슬램 /
        // 착지 웨이브 / 밀어내기 연출 중 확대 축소 차단

        bool isBattleActionAnimating =
            BattleManager.Instance != null &&
            BattleManager.Instance.IsManualZoomLocked;

        if (isBattleActionAnimating)
        {
            // 행동 시작 직전에 입력된 Zoom 목표값까지 폐기한다.
            //
            // 단순히 Mouse / Pinch Zoom만 막으면
            // 이전 프레임에 만들어진 targetWorldScale을 향해
            // UpdateWorldZoom()이 계속 보간할 수 있기 때문에
            // 반드시 현재 배율에서 목표 배율을 고정해야 한다.
            targetWorldScale =
                currentWorldScale;
        }
        else
        {
            // 기물 좌표가 움직이지 않는 안전한 상태에서만
            // PC Wheel Zoom 입력을 허용한다.
            HandleMouseZoom();
        }

        // <변경부분> Pinch의 입력 소유권 판정은
        // Battle 행동 중에도 계속 수행한다.
        //
        // 그래야 행동 중 2 Finger -> 1 Finger로 바뀌어도
        // 남은 손가락이 새 Drag / Tap으로 잘못 이어지지 않는다.
        //
        // 실제 WorldRoot Zoom 변경만 행동 연출 중 차단한다.
        HandleMobilePinchZoom(
            isBattleActionAnimating == false
        );

        if (isBattleActionAnimating == false)
        {
            // 목표 Zoom까지 WorldRoot Scale을 부드럽게 적용한다.
            UpdateWorldZoom();
        }

        // Zoom과 달리 Camera 자체의 위치 이동은
        // WorldRoot의 좌표계를 변경하지 않으므로 기존 동작을 유지한다.

        // PC 좌클릭 Click / Camera Drag 처리
        HandlePCDrag();

        // 모바일 한 손가락 Tap / Camera Drag 처리
        HandleMobileDrag();

        // 현재 Zoom 배율에 맞게 카메라 이동 범위를 제한한다.
        ClampCameraByZoom();
    }

    // <변경부분> 선택한 기물의 이동·공격 동안
    // 목표 타일 중심으로 카메라 이동을 시작한다.
    //
    // 기물 Transform을 직접 추적하지 않으므로
    // 점프, 내려찍기, 반동 애니메이션의 높이 변화는 따라가지 않는다.
    public void StartFollowingMovingTile(
        Transform tileTransform)
    {
        if (followTargetTileWhileMoving == false ||
            tileTransform == null ||
            isPlayingLastPieceAttackCinematic)
        {
            return;
        }

        if (pieceFocusCoroutine != null)
        {
            StopCoroutine(
                pieceFocusCoroutine
            );

            pieceFocusCoroutine =
                null;
        }

        if (movingTileFollowCoroutine != null)
        {
            StopCoroutine(
                movingTileFollowCoroutine
            );
        }

        movingTileFollowTarget =
            tileTransform;

        movingTileFollowCoroutine =
            StartCoroutine(
                FocusOnMovingTileRoutine(
                    tileTransform
                )
            );
    }

    // <변경부분> 목표 타일 중심 이동을 종료한다.
    //
    // keepFinalFocus가 true면 목표 타일 중심을
    // 현재 카메라 위치로 확정한다.
    public void StopFollowingMovingTile(
        bool keepFinalFocus)
    {
        if (movingTileFollowCoroutine != null)
        {
            StopCoroutine(
                movingTileFollowCoroutine
            );

            movingTileFollowCoroutine =
                null;
        }

        if (keepFinalFocus &&
            movingTileFollowTarget != null &&
            isPlayingLastPieceAttackCinematic == false)
        {
            Vector3 requestedPosition =
                new Vector3(
                    movingTileFollowTarget.position.x +
                        movingTileFollowWorldOffset.x,
                    movingTileFollowTarget.position.y +
                        movingTileFollowWorldOffset.y,
                    cameraZPosition
                );

            transform.position =
                GetClampedCameraPosition(
                    requestedPosition,
                    currentWorldScale
                );
        }

        movingTileFollowTarget =
            null;
    }

    // <변경부분> 현재 카메라 위치에서 목표 타일 중심까지
    // 부드럽게 이동한다.
    private IEnumerator FocusOnMovingTileRoutine(
        Transform tileTransform)
    {
        Vector3 startCameraPosition =
            transform.position;

        float safeDuration =
            Mathf.Max(
                0f,
                movingTileFollowDuration
            );

        float elapsedTime =
            0f;

        while (elapsedTime < safeDuration &&
               tileTransform != null &&
               isPlayingLastPieceAttackCinematic == false)
        {
            elapsedTime +=
                Time.unscaledDeltaTime;

            float normalizedTime =
                safeDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime /
                        safeDuration
                    );

            float smoothTime =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    normalizedTime
                );

            Vector3 requestedPosition =
                new Vector3(
                    tileTransform.position.x +
                        movingTileFollowWorldOffset.x,
                    tileTransform.position.y +
                        movingTileFollowWorldOffset.y,
                    cameraZPosition
                );

            Vector3 targetCameraPosition =
                GetClampedCameraPosition(
                    requestedPosition,
                    currentWorldScale
                );

            transform.position =
                Vector3.Lerp(
                    startCameraPosition,
                    targetCameraPosition,
                    smoothTime
                );

            yield return null;
        }

        if (tileTransform != null &&
            isPlayingLastPieceAttackCinematic == false)
        {
            Vector3 requestedPosition =
                new Vector3(
                    tileTransform.position.x +
                        movingTileFollowWorldOffset.x,
                    tileTransform.position.y +
                        movingTileFollowWorldOffset.y,
                    cameraZPosition
                );

            transform.position =
                GetClampedCameraPosition(
                    requestedPosition,
                    currentWorldScale
                );
        }

        movingTileFollowCoroutine =
            null;
    }

    // <변경부분> 클릭한 기물이 올라가 있는 타일을
    // 현재 화면의 중심으로 부드럽게 이동시킨다.
    //
    // 기물 Transform이 아니라 Tile Transform을 사용하므로
    // Select 애니메이션이나 기물 높이 변화에 영향을 받지 않는다.
    public void FocusOnTile(
        Transform tileTransform)
    {
        if (focusCameraOnPieceSelection == false ||
            tileTransform == null ||
            isPlayingStartZoomAnimation ||
            isPlayingLastPieceAttackCinematic)
        {
            return;
        }

        // 이전 클릭 포커스가 진행 중이라면 중단하고
        // 새로 클릭한 타일을 기준으로 다시 이동한다.
        if (pieceFocusCoroutine != null)
        {
            StopCoroutine(
                pieceFocusCoroutine
            );

            pieceFocusCoroutine =
                null;
        }

        pieceFocusCoroutine =
            StartCoroutine(
                FocusOnTileRoutine(
                    tileTransform
                )
            );
    }

    // <변경부분> 현재 카메라 위치에서
    // 선택된 기물이 올라가 있는 타일 중심까지 부드럽게 이동한다.
    private IEnumerator FocusOnTileRoutine(
        Transform tileTransform)
    {
        Vector3 startCameraPosition =
            transform.position;

        float safeDuration =
            Mathf.Max(
                0f,
                pieceFocusMoveDuration
            );

        float elapsedTime =
            0f;

        while (elapsedTime < safeDuration &&
               tileTransform != null &&
               isPlayingLastPieceAttackCinematic == false)
        {
            elapsedTime +=
                Time.unscaledDeltaTime;

            float normalizedTime =
                safeDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime /
                        safeDuration
                    );

            float smoothTime =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    normalizedTime
                );

            // <변경부분> 기물 위치가 아니라
            // 고정된 타일 월드 위치를 카메라 중심으로 사용한다.
            Vector3 requestedPosition =
                new Vector3(
                    tileTransform.position.x +
                        pieceFocusWorldOffset.x,
                    tileTransform.position.y +
                        pieceFocusWorldOffset.y,
                    cameraZPosition
                );

            Vector3 targetCameraPosition =
                GetClampedCameraPosition(
                    requestedPosition,
                    currentWorldScale
                );

            transform.position =
                Vector3.Lerp(
                    startCameraPosition,
                    targetCameraPosition,
                    smoothTime
                );

            yield return null;
        }

        // 코루틴이 정상 종료됐다면
        // 타일 중심 위치를 정확하게 한 번 더 적용한다.
        if (tileTransform != null &&
            isPlayingLastPieceAttackCinematic == false)
        {
            Vector3 requestedPosition =
                new Vector3(
                    tileTransform.position.x +
                        pieceFocusWorldOffset.x,
                    tileTransform.position.y +
                        pieceFocusWorldOffset.y,
                    cameraZPosition
                );

            transform.position =
                GetClampedCameraPosition(
                    requestedPosition,
                    currentWorldScale
                );
        }

        pieceFocusCoroutine =
            null;
    }

    // <변경부분> 마지막 Enemy 공격 전에
    // 기존 카메라 상태를 저장하고 공격 대상 타일 중심으로 빠르게 이동한다.
    //
    // 기물 Transform이 아닌 Tile Transform을 받으므로
    // 공격 애니메이션, 점프, 내려찍기와 무관하게 중심이 고정된다.
    public IEnumerator PrepareLastPieceAttackCinematicRoutine(
        Transform targetTileTransform)
    {
        if (useLastPieceAttackCinematic == false ||
            targetTileTransform == null)
        {
            yield break;
        }

        // 일반 목표 타일 이동 코루틴이 남아 있다면 중단한다.
        if (movingTileFollowCoroutine != null)
        {
            StopCoroutine(
                movingTileFollowCoroutine
            );

            movingTileFollowCoroutine =
                null;
        }

        movingTileFollowTarget =
            null;

        // 기물 선택 포커스가 진행 중이라면 중단한다.
        if (pieceFocusCoroutine != null)
        {
            StopCoroutine(
                pieceFocusCoroutine
            );

            pieceFocusCoroutine =
                null;
        }

        // 전투 시작 줌이 아직 진행 중이면
        // 마지막 공격 연출이 우선하도록 중단한다.
        if (startZoomCoroutine != null)
        {
            StopCoroutine(
                startZoomCoroutine
            );

            startZoomCoroutine =
                null;

            isPlayingStartZoomAnimation =
                false;
        }

        isPlayingLastPieceAttackCinematic =
            true;

        // <변경부분> 마지막 공격 시작 전
        // 카메라 위치와 현재 줌 상태를 저장한다.
        savedCameraPositionBeforeCinematic =
            transform.position;

        savedWorldScaleBeforeCinematic =
            currentWorldScale;

        savedTargetWorldScaleBeforeCinematic =
            targetWorldScale;

        // <변경부분> 기존 시간 배율과 물리 갱신 간격도 저장한다.
        savedTimeScaleBeforeCinematic =
            Time.timeScale;

        savedFixedDeltaTimeBeforeCinematic =
            Time.fixedDeltaTime;

        // <변경부분> 마지막 공격 카메라 기준을
        // 기물이 아닌 고정 타일 Transform으로 저장한다.
        lastPieceAttackTarget =
            targetTileTransform;

        lastPieceAttackTargetWorldPosition =
            targetTileTransform.position;

        Vector3 startCameraPosition =
            transform.position;

        float safeDuration =
            Mathf.Max(
                0f,
                lastPieceFocusMoveDuration
            );

        float elapsedTime =
            0f;

        while (elapsedTime < safeDuration &&
       isPlayingLastPieceAttackCinematic)
        {
            elapsedTime +=
                Time.unscaledDeltaTime;

            UpdateLastPieceAttackTargetPosition();

            float normalizedTime =
                safeDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime /
                        safeDuration
                    );

            float smoothTime =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    normalizedTime
                );

            Vector3 targetCameraPosition =
                new Vector3(
                    lastPieceAttackTargetWorldPosition.x,
                    lastPieceAttackTargetWorldPosition.y,
                    cameraZPosition
                );

            transform.position =
                Vector3.Lerp(
                    startCameraPosition,
                    targetCameraPosition,
                    smoothTime
                );

            yield return null;
        }

        // OnDisable 또는 예외 복구로 시네마틱이 이미 종료됐다면
        // 다시 마지막 적 위치를 적용하지 않고 즉시 종료한다.
        if (isPlayingLastPieceAttackCinematic == false)
        {
            yield break;
        }

        UpdateLastPieceAttackTargetPosition();

        // 이동 완료 후 타일 중심 위치를 정확히 확정한다.
        transform.position =
            new Vector3(
                lastPieceAttackTargetWorldPosition.x,
                lastPieceAttackTargetWorldPosition.y,
                cameraZPosition
            );
    }

    // <변경부분> 실제 공격 시작과 동시에 슬로우 모션과
    // 고정 확대 배율까지의 부드러운 줌을 시작한다.
    public void StartLastPieceAttackSlowMotion()
    {
        if (isPlayingLastPieceAttackCinematic == false)
        {
            return;
        }

        float safeTimeScale =
            Mathf.Clamp(
                lastPieceAttackTimeScale,
                0.01f,
                1f
            );

        Time.timeScale =
            safeTimeScale;

        // 물리 업데이트 간격도 시간 배율에 맞춰 조정한다.
        Time.fixedDeltaTime =
            savedFixedDeltaTimeBeforeCinematic *
            safeTimeScale;

        if (lastPieceAttackZoomCoroutine != null)
        {
            StopCoroutine(
                lastPieceAttackZoomCoroutine
            );
        }

        lastPieceAttackZoomCoroutine =
     StartCoroutine(
         PlayLastPieceAttackZoomRoutine()
     );
    }

    // 마지막 적 공격 후 Born과 Color Adjustment는 정상 속도로 재생하되,
    // 카메라 Zoom과 위치는 기존 시네마틱 복귀 시점까지 유지한다.
    // 여러 번 호출되어도 최초 저장한 시간 설정으로만 복원한다.
    public void RestoreLastPieceAttackTimeScaleOnly()
    {
        if (isPlayingLastPieceAttackCinematic == false)
        {
            return;
        }

        Time.timeScale =
            savedTimeScaleBeforeCinematic;

        Time.fixedDeltaTime =
            savedFixedDeltaTimeBeforeCinematic;
    }

    // <변경부분> 공격 중 대상 위치를 계속 중심에 두면서
    // 현재 줌에서 마지막 공격용 줌까지 확대한다.
    private IEnumerator PlayLastPieceAttackZoomRoutine()
    {
        float startScale =
            currentWorldScale;

        float targetScale =
            Mathf.Clamp(
                lastPieceAttackWorldScale,
                minWorldScale,
                maxWorldScale
            );

        float safeDuration =
            Mathf.Max(
                0f,
                lastPieceAttackZoomDuration
            );

        float elapsedTime =
            0f;

        while (elapsedTime < safeDuration &&
               isPlayingLastPieceAttackCinematic)
        {
            // 슬로우 모션과 관계없이 카메라 줌은 원래 속도로 진행한다.
            elapsedTime +=
                Time.unscaledDeltaTime;

            UpdateLastPieceAttackTargetPosition();

            float normalizedTime =
                safeDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime /
                        safeDuration
                    );

            float smoothTime =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    normalizedTime
                );

            currentWorldScale =
                Mathf.Lerp(
                    startScale,
                    targetScale,
                    smoothTime
                );

            targetWorldScale =
                currentWorldScale;

            ApplyWorldZoom();

            // 확대 중에도 공격 위치를 계속 화면 중심에 유지한다.
            transform.position =
                new Vector3(
                    lastPieceAttackTargetWorldPosition.x,
                    lastPieceAttackTargetWorldPosition.y,
                    cameraZPosition
                );

            yield return null;
        }

        if (isPlayingLastPieceAttackCinematic)
        {
            currentWorldScale =
                targetScale;

            targetWorldScale =
                targetScale;

            ApplyWorldZoom();
        }

        lastPieceAttackZoomCoroutine =
            null;
    }

    // 마지막 Enemy 공격 시네마틱을 즉시 종료하고
    // 시작 전에 저장했던 카메라 / 줌 / 시간 상태로 복구한다.
    //
    // 정상적인 공격 종료에서는 아래의
    // RestoreAfterLastPieceAttackCinematicRoutine()을 사용하고,
    // 기물 소실 / Scene 종료 / Controller 비활성화처럼
    // Coroutine을 끝까지 진행할 수 없는 예외 상황에서 사용한다.
    public void RestoreLastPieceAttackCinematicImmediately()
    {
        if (isPlayingLastPieceAttackCinematic == false)
        {
            return;
        }

        // 진행 중인 마지막 공격 Zoom Coroutine을 먼저 정리한다.
        if (lastPieceAttackZoomCoroutine != null)
        {
            StopCoroutine(
                lastPieceAttackZoomCoroutine
            );

            lastPieceAttackZoomCoroutine =
                null;
        }

        // 시네마틱 시작 전에 저장했던
        // 게임 시간 배율과 물리 업데이트 간격을 즉시 복구한다.
        Time.timeScale =
            savedTimeScaleBeforeCinematic;

        Time.fixedDeltaTime =
            savedFixedDeltaTimeBeforeCinematic;

        // 카메라 위치와 World Zoom도
        // 시네마틱 시작 전 상태로 즉시 복구한다.
        transform.position =
            savedCameraPositionBeforeCinematic;

        currentWorldScale =
            savedWorldScaleBeforeCinematic;

        targetWorldScale =
            savedTargetWorldScaleBeforeCinematic;

        ApplyWorldZoom();
        ClampCameraByZoom();

        // 마지막 공격 추적 상태를 완전히 초기화한다.
        lastPieceAttackTarget =
            null;

        isPlayingLastPieceAttackCinematic =
            false;
    }


    // 마지막 Enemy 공격이 끝난 뒤
    // 시간 배율을 정상화하고 이전 카메라 위치와 줌으로 복구한다.
    public IEnumerator RestoreAfterLastPieceAttackCinematicRoutine()
    {
        if (isPlayingLastPieceAttackCinematic == false)
        {
            yield break;
        }

        if (lastPieceAttackZoomCoroutine != null)
        {
            StopCoroutine(
                lastPieceAttackZoomCoroutine
            );

            lastPieceAttackZoomCoroutine =
                null;
        }

        // <변경부분> 공격 애니메이션이 끝났으므로
        // 기존 시간 배율과 물리 업데이트 간격을 먼저 복구한다.
        Time.timeScale =
            savedTimeScaleBeforeCinematic;

        Time.fixedDeltaTime =
            savedFixedDeltaTimeBeforeCinematic;

        Vector3 restoreStartPosition =
            transform.position;

        float restoreStartScale =
            currentWorldScale;

        float safeDuration =
            Mathf.Max(
                0f,
                lastPieceAttackRestoreDuration
            );

        float elapsedTime =
            0f;

        while (elapsedTime < safeDuration)
        {
            elapsedTime +=
                Time.unscaledDeltaTime;

            float normalizedTime =
                safeDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsedTime /
                        safeDuration
                    );

            float smoothTime =
                Mathf.SmoothStep(
                    0f,
                    1f,
                    normalizedTime
                );

            transform.position =
                Vector3.Lerp(
                    restoreStartPosition,
                    savedCameraPositionBeforeCinematic,
                    smoothTime
                );

            currentWorldScale =
                Mathf.Lerp(
                    restoreStartScale,
                    savedWorldScaleBeforeCinematic,
                    smoothTime
                );

            targetWorldScale =
                currentWorldScale;

            ApplyWorldZoom();

            yield return null;
        }

        // <변경부분> 오차 없이 원래 위치와 배율 확정
        transform.position =
            savedCameraPositionBeforeCinematic;

        currentWorldScale =
            savedWorldScaleBeforeCinematic;

        targetWorldScale =
            savedTargetWorldScaleBeforeCinematic;

        ApplyWorldZoom();
        ClampCameraByZoom();

        lastPieceAttackTarget =
            null;

        isPlayingLastPieceAttackCinematic =
            false;
    }

    // <변경부분> 대상이 살아 있는 동안 현재 월드 위치를 갱신하고,
    // 제거된 뒤에는 마지막으로 저장한 공격 위치를 유지한다.
    private void UpdateLastPieceAttackTargetPosition()
    {
        if (lastPieceAttackTarget != null)
        {
            lastPieceAttackTargetWorldPosition =
                lastPieceAttackTarget.position;
        }
    }

    // <변경부분>
    // 최대 Zoom Out 상태에서 화면에 보이는 전체 영역을 기준으로
    // 현재 Zoom에서 Camera가 이동할 수 있는 범위를 계산한다.
    //
    // 최대 Zoom Out:
    // 이동 거리 0
    //
    // Zoom In:
    // 확대되어 화면 밖으로 밀려난 영역만큼 Camera 이동 허용
    //
    // 따라서 어떤 Zoom 상태에서도 Camera를 이동하면
    // 최대 Zoom Out에서 보였던 전체 영역을 끝까지 확인할 수 있다.
    private void GetCameraMovementRange(
        float worldScale,
        out float minX,
        out float maxX,
        out float minY,
        out float maxY)
    {
        float safeMinWorldScale =
            Mathf.Max(
                0.0001f,
                minWorldScale
            );

        float safeWorldScale =
            Mathf.Max(
                safeMinWorldScale,
                worldScale
            );

        // 최대 Zoom Out 대비 현재 확대 비율.
        //
        // Min World Scale과 같으면 1.
        // 두 배 확대된 상태라면 2.
        float zoomRatio =
            safeWorldScale /
            safeMinWorldScale;

        float zoomMoveRate =
            Mathf.Max(
                0f,
                zoomRatio - 1f
            );


        // Camera 자체의 화면 절반 크기.
        //
        // WorldRoot Scale 방식 Zoom이므로
        // Camera Orthographic Size 자체는 바뀌지 않는다.
        float halfViewHeight =
            cam != null
                ? Mathf.Max(
                    0f,
                    cam.orthographicSize
                )
                : 0f;

        float halfViewWidth =
            halfViewHeight *
            (
                cam != null
                    ? Mathf.Max(
                        0.0001f,
                        cam.aspect
                    )
                    : 1f
            );


        // 확대 때문에 최대 Zoom Out 영역 중
        // 화면 밖으로 밀려난 양만큼만 이동을 허용한다.
        float allowedX =
            halfViewWidth *
            zoomMoveRate;

        float allowedY =
            halfViewHeight *
            zoomMoveRate;


        minX =
            baseCameraPosition.x -
            allowedX;

        maxX =
            baseCameraPosition.x +
            allowedX;

        minY =
            baseCameraPosition.y -
            allowedY;

        maxY =
            baseCameraPosition.y +
            allowedY;
    }


    // <변경부분>
    // 현재 Zoom 상태에서 허용되는 Camera 이동 범위 안으로
    // 요청된 위치를 제한한다.
    private Vector3 GetClampedCameraPosition(
        Vector3 requestedPosition,
        float worldScale)
    {
        GetCameraMovementRange(
            worldScale,
            out float minX,
            out float maxX,
            out float minY,
            out float maxY
        );

        return new Vector3(
            Mathf.Clamp(
                requestedPosition.x,
                minX,
                maxX
            ),
            Mathf.Clamp(
                requestedPosition.y,
                minY,
                maxY
            ),
            baseCameraPosition.z
        );
    }

    // PC 마우스 휠 확대/축소 처리
    private void HandleMouseZoom()
    {
        // 마우스 휠 입력값
        float scroll = Input.mouseScrollDelta.y;

        // 휠 입력이 없으면 종료
        if (Mathf.Abs(scroll) <= 0.01f)
        {
            return;
        }

        // 휠 위로 올리면 월드 확대, 아래로 내리면 월드 축소
        targetWorldScale += scroll * mouseZoomSpeed;

        // 월드 확대 배율 제한
        targetWorldScale = Mathf.Clamp(targetWorldScale, minWorldScale, maxWorldScale);
    }

    // <변경부분> 모바일 두 손가락 Pinch 확대/축소 처리.
    //
    // Pinch가 시작되는 순간 기존 1 Finger Tap / Drag 후보를 취소하고,
    // 두 손가락이 모두 떨어질 때까지 1 Finger Gesture 재시작을 막는다.
    private void HandleMobilePinchZoom(
        bool allowZoom)
    {
        // 손가락이 모두 떨어지면
        // 다음 Gesture를 받을 수 있도록 상태를 초기화한다.
        if (Input.touchCount == 0)
        {
            isMobilePinchActive =
                false;

            isMobilePinchAllowed =
                false;

            waitForAllMobileTouchesReleased =
                false;

            return;
        }

        // 한 손가락만 남았다면 Pinch 자체는 종료한다.
        //
        // 단 waitForAllMobileTouchesReleased는 유지한다.
        // 따라서 Pinch 후 남은 한 손가락으로
        // Camera Drag가 즉시 재개되지 않는다.
        if (Input.touchCount < 2)
        {
            isMobilePinchActive =
                false;

            isMobilePinchAllowed =
                false;

            return;
        }

        // 세 손가락 이상 입력은 지원하지 않는다.
        // 기존 1 Finger 후보를 취소하고 모두 뗄 때까지 기다린다.
        if (Input.touchCount != 2)
        {
            CancelMobileSingleTouchGesture();

            isMobilePinchActive =
                false;

            isMobilePinchAllowed =
                false;

            waitForAllMobileTouchesReleased =
                true;

            return;
        }

        Touch touch0 =
            Input.GetTouch(0);

        Touch touch1 =
            Input.GetTouch(1);

        // 두 번째 손가락이 들어온 최초 프레임에
        // Pinch가 이번 Gesture의 입력 소유권을 가져간다.
        if (isMobilePinchActive == false)
        {
            CancelMobileSingleTouchGesture();

            isMobilePinchActive =
                true;

            waitForAllMobileTouchesReleased =
                true;

            // UI 위에 위치한 손가락이 하나라도 있으면
            // 뒤쪽 Battle World Zoom이 반응하지 않도록 한다.
            isMobilePinchAllowed =
                Tile.IsScreenPositionOverUI(
                    touch0.position
                ) == false &&
                Tile.IsScreenPositionOverUI(
                    touch1.position
                ) == false;
        }

        // Battle Action 중이거나
        // UI Touch가 포함된 Pinch라면 실제 Zoom은 하지 않는다.
        //
        // 단 Pinch 입력 소유권 자체는 계속 유지한다.
        if (isMobilePinchAllowed == false ||
            allowZoom == false)
        {
            return;
        }

        // 손가락이 새로 추가되거나 제거되는 프레임에는
        // 이전 위치 계산이 불안정할 수 있으므로 Zoom을 적용하지 않는다.
        if (touch0.phase == TouchPhase.Began ||
            touch1.phase == TouchPhase.Began ||
            touch0.phase == TouchPhase.Ended ||
            touch1.phase == TouchPhase.Ended ||
            touch0.phase == TouchPhase.Canceled ||
            touch1.phase == TouchPhase.Canceled)
        {
            return;
        }

        // 이전 프레임의 두 Touch 위치
        Vector2 previousTouch0 =
            touch0.position -
            touch0.deltaPosition;

        Vector2 previousTouch1 =
            touch1.position -
            touch1.deltaPosition;

        // 이전 프레임의 두 손가락 거리
        float previousDistance =
            Vector2.Distance(
                previousTouch0,
                previousTouch1
            );

        // 현재 프레임의 두 손가락 거리
        float currentDistance =
            Vector2.Distance(
                touch0.position,
                touch1.position
            );

        // 두 손가락 사이 거리 변화량
        float pinchDelta =
            currentDistance -
            previousDistance;

        // 벌리면 확대 / 오므리면 축소
        targetWorldScale +=
            pinchDelta *
            pinchZoomSpeed;

        targetWorldScale =
            Mathf.Clamp(
                targetWorldScale,
                minWorldScale,
                maxWorldScale
            );
    }

    // 월드 확대 배율 부드럽게 적용
    private void UpdateWorldZoom()
    {
        // 현재 월드 확대 배율을 목표 배율로 부드럽게 이동
        currentWorldScale = Mathf.Lerp(
            currentWorldScale,
            targetWorldScale,
            Time.deltaTime * zoomSmoothSpeed
        );

        // 월드 확대 적용
        ApplyWorldZoom();
    }

    // WorldRoot Scale 기준 확대/축소 적용
    private void ApplyWorldZoom()
    {
        // 월드 루트가 없으면 종료
        if (worldRoot == null)
        {
            return;
        }

        // WorldRoot 전체 스케일 변경
        worldRoot.localScale = new Vector3(
            currentWorldScale,
            currentWorldScale,
            1f
        );
    }

    private void HandlePCDrag()
    {
        // <변경부분> 모바일 빌드에서는 Touch 입력이
        // Legacy Mouse 입력으로 함께 전달될 수 있다.
        //
        // 모바일 입력은 HandleMobileDrag() /
        // HandleMobilePinchZoom()에서 전담하므로
        // PC Mouse 처리기가 같은 Touch를 중복 처리하지 않게 차단한다.
        //
        // 이 보호가 없으면 한 번의 모바일 Tap이
        // PC SelectTile + Mobile SelectTile로 두 번 전달되어
        // 이동/공격의 1차 확인과 2차 실행이 한 번에 발생할 수 있다.
        if (Application.isMobilePlatform)
        {
            ResetPCDragState();
            return;
        }

        // 좌클릭을 새로 누른 순간
        if (Input.GetMouseButtonDown(0))
        {
            ResetPCDragState();

            // UI에서 시작한 좌클릭은
            // Camera / Battle World 입력이 가져가지 않는다.
            if (Tile.IsPointerOverUI())
            {
                return;
            }

            isPCDragCandidate =
                true;

            pcDragStartScreenPosition =
                Input.mousePosition;

            pcPressedTile =
                GetTileAtScreenPosition(
                    pcDragStartScreenPosition
                );

            return;
        }

        if (isPCDragCandidate == false)
        {
            return;
        }

        if (Input.GetMouseButtonUp(0))
        {
            if (isPCDragging == false &&
                pcPressedTile != null &&
                Tile.IsPointerOverUI() == false &&
                BattleManager.Instance != null)
            {
                Tile releasedTile =
                    GetTileAtScreenPosition(
                        Input.mousePosition
                    );

                if (releasedTile ==
                    pcPressedTile)
                {
                    BattleManager.Instance
                        .SelectTile(
                            pcPressedTile
                        );
                }
            }

            ResetPCDragState();

            return;
        }

        if (Input.GetMouseButton(0) == false)
        {
            ResetPCDragState();
            return;
        }

        if (isPCDragging == false)
        {
            float dragDistance =
                Vector2.Distance(
                    pcDragStartScreenPosition,
                    Input.mousePosition
                );

            if (dragDistance <
                pcDragStartThresholdPixels)
            {
                return;
            }

            isPCDragging =
                true;

            if (pieceFocusCoroutine != null)
            {
                StopCoroutine(
                    pieceFocusCoroutine
                );

                pieceFocusCoroutine =
                    null;
            }
        }

        if (CanUseManualDrag == false)
        {
            return;
        }

        float moveX =
            Input.GetAxis(
                "Mouse X"
            );

        float moveY =
            Input.GetAxis(
                "Mouse Y"
            );

        float zoomAdjustedSpeed =
            mouseDragSpeed /
            currentWorldScale;

        transform.position -=
            new Vector3(
                moveX *
                    zoomAdjustedSpeed,
                moveY *
                    zoomAdjustedSpeed,
                0f
            );
    }


    // <변경부분>
    // 실제 타일 클릭 판정과 동일한 방식으로
    // 현재 포인터 아래의 타일을 조회한다.
    // 선택 및 이동 명령은 실행하지 않는다.
    public Tile GetBattleHoverTile()
    {
        if (cam == null ||
            !isActiveAndEnabled ||
            isPCDragging ||
            isMobileDragging)
        {
            return null;
        }

        Vector2 screenPosition;

        if (Input.touchCount > 0)
        {
            if (Input.touchCount != 1)
            {
                return null;
            }

            Touch touch = Input.GetTouch(0);

            if (touch.phase == TouchPhase.Ended ||
                touch.phase == TouchPhase.Canceled)
            {
                return null;
            }

            screenPosition = touch.position;
        }
        else
        {
            if (!Input.mousePresent)
            {
                return null;
            }

            screenPosition = Input.mousePosition;
        }

        if (!cam.pixelRect.Contains(screenPosition))
        {
            return null;
        }

        if (Tile.IsScreenPositionOverUI(screenPosition))
        {
            return null;
        }

        return GetTileAtScreenPosition(
            screenPosition
        );
    }


    private Tile GetTileAtScreenPosition(
    Vector2 screenPosition)
    {
        if (cam == null)
        {
            return null;
        }

        // 현재 Camera에서 보드가 위치한 Z = 0 평면까지의
        // 화면 좌표를 World 좌표로 변환한다.
        float worldPlaneDistance =
        Mathf.Abs(
            transform.position.z
        );

    Vector3 worldPosition =
        cam.ScreenToWorldPoint(
            new Vector3(
                screenPosition.x,
                screenPosition.y,
                worldPlaneDistance
            )
        );

    Collider2D[] hitColliders =
        Physics2D.OverlapPointAll(
            new Vector2(
                worldPosition.x,
                worldPosition.y
            )
        );

    for (int i = 0;
         i < hitColliders.Length;
         i++)
    {
        Collider2D hitCollider =
            hitColliders[i];

        if (hitCollider == null)
        {
            continue;
        }

        Tile tile =
            hitCollider.GetComponent<Tile>();

        if (tile == null)
        {
            tile =
                hitCollider
                    .GetComponentInParent<Tile>();
        }

        if (tile != null)
        {
            return tile;
        }
    }

    // Tile이 없다는 것은 보드 바깥 배경 영역이므로
    // BattleManager에서 Drag 가능 영역으로 처리할 수 있다.
    return null;
}


    // <변경부분> 현재 PC 좌클릭의
    // Click / Drag 판정 상태를 완전히 초기화한다.
    private void ResetPCDragState()
    {
        isPCDragCandidate =
            false;

        isPCDragging =
            false;

        pcDragStartScreenPosition =
            Vector2.zero;

        pcPressedTile =
            null;
    }



    // <변경부분> 현재 1 Finger Tap / Drag 후보만 초기화한다.
    //
    // Pinch 소유권과 모든 Touch Release 대기 상태는
    // 별도로 유지한다.
    private void CancelMobileSingleTouchGesture()
    {
        isMobileSingleTouchCandidate =
            false;

        isMobileDragging =
            false;

        mobilePrimaryFingerId =
            -1;

        mobileDragStartScreenPosition =
            Vector2.zero;

        mobilePressedTile =
            null;
    }


    // <변경부분> 모바일 Gesture 상태 전체를 초기화한다.
    private void ResetMobileGestureState()
    {
        CancelMobileSingleTouchGesture();

        isMobilePinchActive =
            false;

        isMobilePinchAllowed =
            false;

        waitForAllMobileTouchesReleased =
            false;
    }


    // <변경부분> 모바일 한 손가락 입력을
    // Tap과 Camera Drag로 구분하여 처리한다.
    //
    // Tap:
    // 같은 Tile에서 Threshold 미만으로 Touch End
    //
    // Drag:
    // Threshold 이상 이동하면 Camera가 입력을 소유한다.
    private void HandleMobileDrag()
    {
        // 모든 손가락이 떨어진 프레임에는
        // 다음 Gesture를 받을 수 있도록 상태를 정리한다.
        if (Input.touchCount == 0)
        {
            CancelMobileSingleTouchGesture();

            if (isMobilePinchActive == false)
            {
                waitForAllMobileTouchesReleased =
                    false;
            }

            return;
        }

        // 한 손가락 Gesture만 여기서 처리한다.
        //
        // 두 손가락 이상은
        // HandleMobilePinchZoom()이 입력을 소유한다.
        if (Input.touchCount != 1)
        {
            return;
        }

        // Pinch가 끝난 뒤 한 손가락만 남아 있거나
        // UI에서 시작한 Touch가 유지 중이면
        // 새 Drag / Tap을 만들지 않는다.
        if (waitForAllMobileTouchesReleased)
        {
            return;
        }

        Touch touch =
            Input.GetTouch(0);

        // 새 1 Finger Gesture 시작
        if (touch.phase == TouchPhase.Began)
        {
            CancelMobileSingleTouchGesture();

            // UI에서 시작한 Touch는
            // 이번 손가락이 완전히 떨어질 때까지
            // Battle World Gesture 후보로 전환하지 않는다.
            if (Tile.IsScreenPositionOverUI(
                    touch.position))
            {
                waitForAllMobileTouchesReleased =
                    true;

                return;
            }

            isMobileSingleTouchCandidate =
                true;

            mobilePrimaryFingerId =
                touch.fingerId;

            mobileDragStartScreenPosition =
                touch.position;

            // 보드 밖에서 시작하면 null을 저장한다.
            //
            // Drag는 가능하지만 짧은 Tap으로
            // Battle 행동은 발생하지 않는다.
            mobilePressedTile =
                GetTileAtScreenPosition(
                    touch.position
                );

            return;
        }

        // 최초 Gesture를 시작한 Finger만 계속 처리한다.
        if (isMobileSingleTouchCandidate == false ||
            touch.fingerId != mobilePrimaryFingerId)
        {
            return;
        }

        // Touch가 끝나면 Drag 여부를 기준으로 Tap을 확정한다.
        if (touch.phase == TouchPhase.Ended ||
            touch.phase == TouchPhase.Canceled)
        {
            bool shouldExecuteTap =
                touch.phase == TouchPhase.Ended &&
                isMobileDragging == false &&
                mobilePressedTile != null &&
                BattleManager.Instance != null &&
                Tile.IsScreenPositionOverUI(
                    touch.position
                ) == false;

            if (shouldExecuteTap)
            {
                Tile releasedTile =
                    GetTileAtScreenPosition(
                        touch.position
                    );

                // 처음 누른 Tile과 손을 뗀 Tile이 같을 때만
                // 기존 Battle Click을 실행한다.
                //
                // 따라서 Drag 직전 또는 손가락 흔들림 때문에
                // 다른 Tile을 잘못 선택하지 않는다.
                if (releasedTile ==
                    mobilePressedTile)
                {
                    BattleManager.Instance
                        .SelectTile(
                            mobilePressedTile
                        );
                }
            }

            CancelMobileSingleTouchGesture();

            return;
        }

        // 움직이지 않은 손가락은 Tap 후보 상태로 계속 유지한다.
        if (touch.phase != TouchPhase.Moved)
        {
            return;
        }

        // 아직 Drag로 확정되지 않았다면
        // 최초 Touch 위치에서 움직인 전체 거리를 검사한다.
        if (isMobileDragging == false)
        {
            float dragDistance =
                Vector2.Distance(
                    mobileDragStartScreenPosition,
                    touch.position
                );

            if (dragDistance <
                mobileDragStartThresholdPixels)
            {
                return;
            }

            // Threshold를 넘은 순간부터
            // 이번 입력은 Tap이 아닌 Camera Drag로 확정한다.
            isMobileDragging =
                true;

            // 기물 선택으로 진행 중이던 자동 Camera Focus보다
            // 사용자의 수동 Drag를 우선한다.
            if (pieceFocusCoroutine != null)
            {
                StopCoroutine(
                    pieceFocusCoroutine
                );

                pieceFocusCoroutine =
                    null;
            }
        }

        // Drag Gesture 자체는 이미 확정했다.
        //
        // 현재 Battle 상태 또는 최소 Zoom 때문에
        // 수동 Camera 이동이 잠겨 있다면 위치만 변경하지 않는다.
        //
        // 이 경우에도 Tap으로 되돌아가지는 않는다.
        if (CanUseManualDrag == false)
        {
            return;
        }

        // 확대된 상태일수록 이동량을 줄여
        // 기존 Camera 조작감을 유지한다.
        float zoomAdjustedSpeed =
            touchDragSpeed /
            Mathf.Max(
                0.01f,
                currentWorldScale
            );

        transform.position -=
            new Vector3(
                touch.deltaPosition.x *
                    zoomAdjustedSpeed,
                touch.deltaPosition.y *
                    zoomAdjustedSpeed,
                0f
            );
    }

    // <변경부분>
    // 최대 Zoom Out 상태에서는
    // 전체 탐색 영역이 이미 화면에 보이므로 Camera 이동을 막는다.
    //
    // 그보다 확대된 상태에서만 Camera 이동을 허용한다.
    private bool CanMoveCameraByZoom()
    {
        return
            currentWorldScale >
            minWorldScale +
            minZoomMoveThreshold;
    }


    // <변경부분>
    // 최대 Zoom Out에서 보였던 전체 영역을 기준으로
    // 현재 Zoom에 필요한 Camera 이동 범위를 계산하고 제한한다.
    private void ClampCameraByZoom()
    {
        Vector3 pos =
            transform.position;


        GetCameraMovementRange(
            currentWorldScale,
            out float minX,
            out float maxX,
            out float minY,
            out float maxY
        );


        pos.x =
            Mathf.Clamp(
                pos.x,
                minX,
                maxX
            );

        pos.y =
            Mathf.Clamp(
                pos.y,
                minY,
                maxY
            );


        transform.position =
            new Vector3(
                pos.x,
                pos.y,
                baseCameraPosition.z
            );
    }
}