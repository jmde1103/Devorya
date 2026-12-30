using System.Collections.Generic;
using UnityEngine;
using Spine.Unity;

[DisallowMultipleComponent]
public sealed class JelluKingOrbSummon : MonoBehaviour
{
    // =====================================================
    // References
    // =====================================================

    [Header("Orb Prefab")]

    [SerializeField]
    private SkeletonAnimation orbPrefab;


    [Header("Spine Animation")]

    [SerializeField]
    private string bornAnimation = "Born";

    [SerializeField]
    private string idleAnimation = "Idle";

    [SerializeField]
    private string splashAnimation = "Splash";


    // =====================================================
    // Spawn
    // =====================================================

    [Header("Spawn Position")]

    [SerializeField]
    private Transform spawnPoint;

    [SerializeField]
    private string spawnBoneName = "";

    [SerializeField]
    private Vector2 spawnOffset =
        new Vector2(0f, 0.65f);

    [SerializeField]
    private Vector2 landingOffset =
        Vector2.zero;


    // =====================================================
    // Flight
    // =====================================================

    [Header("Flight Settings")]

    [SerializeField, Min(0.1f)]
    private float baseFlightDuration = 0.58f;

    [SerializeField, Min(0.01f)]
    private float landingInterval = 0.12f;

    [SerializeField, Min(0.01f)]
    private float minArcHeight = 1.2f;

    [SerializeField, Min(0.01f)]
    private float maxArcHeight = 2.2f;


    // =====================================================
    // Scale
    // =====================================================

    [Header("Orb Scale")]

    [SerializeField, Min(0.01f)]
    private float orbScale = 1f;

    [SerializeField, Min(0.01f)]
    private float startScale = 0.8f;

    [SerializeField, Min(0.01f)]
    private float apexScale = 1.25f;

    [SerializeField, Min(0.01f)]
    private float landingScale = 1f;


    // =====================================================
    // Landing
    // =====================================================

    [Header("Splash Settings")]

    [SerializeField, Range(0f, 1f)]
    private float pieceSpawnNormalizedTime = 0.25f;

    [Tooltip("Splash 애니메이션 전용 위치 보정")]
    [SerializeField]
    private Vector2 splashOffset =
        new Vector2(0f, 0.2f);


    // =====================================================
    // Orb Color
    // =====================================================

    [Header("Orb Color Settings")]

    [SerializeField]
    private bool usePieceColor = true;

    [Tooltip("기물별 색상 적용 강도")]
    [SerializeField, Range(0f, 1f)]
    private float orbColorStrength = 0.75f;

    [Tooltip("기존 Spine 셰이더의 밝기 조절")]
    [SerializeField, Range(0f, 2f)]
    private float orbBrightness = 1.2f;

    private static readonly int OrbBrightnessId =
        Shader.PropertyToID("_Brightness");


    [Header("Piece Colors")]

    [SerializeField]
    private Color pawnColor =
        new Color32(105, 175, 255, 255);

    [SerializeField]
    private Color kingColor =
        new Color32(255, 160, 75, 255);

    [SerializeField]
    private Color bishopColor =
        new Color32(190, 135, 90, 255);

    [SerializeField]
    private Color knightColor =
        new Color32(105, 225, 145, 255);

    [SerializeField]
    private Color rookColor =
        new Color32(225, 225, 225, 255);

    [SerializeField]
    private Color defaultColor =
        Color.white;


    [Header("Sorting")]

    [SerializeField]
    private int flightSortingOrder = 200;

    [SerializeField]
    private int splashSortingOffset = -1;


    // =====================================================
    // Runtime
    // =====================================================

    private sealed class Orb
    {
        public PieceData data;

        public Vector2Int position;

        public Tile tile;

        public SkeletonAnimation visual;

        public Renderer renderer;

        public Vector3 start;

        public Vector3 prefabScale;

        public float distance;

        public float height;

        public float duration;

        public float elapsed;

        public float splashDuration;

        public float splashElapsed;

        public bool idleStarted;

        public bool landed;

        public bool spawned;

        public bool finished;

        public float bornDuration;
    }


    private readonly List<Orb> orbs =
        new List<Orb>();

    private BossBattleController owner;

    private BattleManager battle;

    private Transform worldRoot;

    private bool running;


    public bool IsPlaying => running;


    // =====================================================
    // 소환 시작
    // =====================================================

    public bool Begin(BossBattleController boss)
    {
        if (running ||
            boss == null ||
            !boss.IsInitialized ||
            !isActiveAndEnabled ||
            orbPrefab == null ||
            boss.SummonData == null ||
            boss.SummonBattleManager == null ||
            boss.SummonWorldRoot == null ||
            orbPrefab.skeletonDataAsset == null)
        {
            Debug.LogWarning(
                "[JelluOrb] 소환 설정을 확인하세요.",
                this
            );

            return false;
        }


        var skeletonData =
            orbPrefab.skeletonDataAsset.GetSkeletonData(true);

        if (skeletonData == null ||
            skeletonData.FindAnimation(bornAnimation) == null ||
            skeletonData.FindAnimation(idleAnimation) == null ||
            skeletonData.FindAnimation(splashAnimation) == null)
        {
            Debug.LogError(
                "[JelluOrb] Born / Idle / Splash 이름 확인",
                this
            );

            return false;
        }


        owner = boss;

        battle = boss.SummonBattleManager;

        worldRoot = boss.SummonWorldRoot;

        orbs.Clear();


        Vector3 origin = GetSpawnPosition();

        Vector3 ground =
            boss.MovementController.MovementRoot.position;


        // 기존 소환 계획 재사용

        bool success = battle.TrySummonBossPieces(
            boss,
            boss.SummonData,
            (data, position, tile) =>
            {
                if (tile == null)
                {
                    return;
                }

                Orb orb = new Orb();

                orb.data = data;

                orb.position = position;

                orb.tile = tile;

                orb.start = origin;

                orb.distance =
                    Vector2.Distance(
                        ground,
                        tile.transform.position
                    );

                orbs.Add(orb);
            }
        );


        if (!success || orbs.Count == 0)
        {
            Debug.LogWarning(
                "[JelluOrb] 소환할 대상이 없습니다.",
                this
            );

            Cleanup();

            return false;
        }


        // 가까운 구체부터 착지

        orbs.Sort(
            (a, b) =>
                a.distance.CompareTo(b.distance)
        );


        for (int i = 0; i < orbs.Count; i++)
        {
            if (!CreateOrb(orbs[i], i))
            {
                Cleanup();

                return false;
            }
        }


        running = true;

        return true;
    }


    // =====================================================
    // 발사 위치
    // =====================================================

    private Vector3 GetSpawnPosition()
    {
        Vector3 result =
            owner.MovementController.MovementRoot.position;

        if (spawnPoint != null)
        {
            result = spawnPoint.position;
        }
        else if (!string.IsNullOrWhiteSpace(spawnBoneName))
        {
            var anim =
                owner.AnimationController.SkeletonAnimation;

            if (anim != null && anim.Skeleton != null)
            {
                var bone =
                    anim.Skeleton.FindBone(spawnBoneName);

                if (bone != null)
                {
                    result =
                        bone.GetWorldPosition(anim.transform);
                }
            }
        }

        result += worldRoot.TransformVector(
            new Vector3(
                spawnOffset.x,
                spawnOffset.y,
                0f
            )
        );

        return result;
    }


    // =====================================================
    // 구체 생성
    // =====================================================

    private bool CreateOrb(Orb orb, int index)
    {
        orb.visual = Instantiate(
            orbPrefab,
            worldRoot,
            false
        );

        orb.visual.gameObject.SetActive(true);

        orb.visual.transform.position = orb.start;

        orb.prefabScale =
            orb.visual.transform.localScale;

        orb.renderer =
            orb.visual.GetComponent<Renderer>();


        if (orb.visual.Skeleton == null ||
            orb.visual.AnimationState == null)
        {
            Debug.LogError(
                "[JelluOrb] Spine 초기화 실패",
                this
            );

            return false;
        }


        if (orb.renderer != null)
        {
            orb.renderer.sortingOrder =
                flightSortingOrder;
        }


        orb.duration =
            Mathf.Max(0.1f, baseFlightDuration) +
            index * Mathf.Max(0.01f, landingInterval);

        orb.height =
            Random.Range(
                Mathf.Min(minArcHeight, maxArcHeight),
                Mathf.Max(minArcHeight, maxArcHeight)
            ) * Mathf.Abs(worldRoot.lossyScale.y);


        var track =
            orb.visual.AnimationState.SetAnimation(
                0,
                bornAnimation,
                false
            );

        if (track == null || track.Animation == null)
        {
            return false;
        }


        // Born이 너무 길면 비행시간에 맞춰 재생 속도 조정

        orb.bornDuration =
            Mathf.Min(
                track.Animation.Duration,
                orb.duration * 0.42f
            );

        if (orb.bornDuration > 0.001f)
        {
            track.TimeScale =
                track.Animation.Duration /
                orb.bornDuration;
        }


        ApplyScale(orb, startScale);

        ApplyOrbColor(orb);

        return true;
    }


    // =====================================================
    // Update
    // =====================================================

    private void Update()
    {
        if (!running)
        {
            return;
        }

        if (owner == null ||
            !owner.IsInitialized ||
            !owner.IsAttackChanceReturning ||
            battle == null ||
            battle.IsBattleEnded ||
            worldRoot == null)
        {
            Cleanup();

            return;
        }


        bool allFinished = true;

        foreach (Orb orb in orbs)
        {
            if (orb.finished)
            {
                continue;
            }

            if (orb.visual == null || orb.tile == null)
            {
                if (orb.visual != null)
                {
                    Destroy(orb.visual.gameObject);
                }

                orb.finished = true;

                continue;
            }

            if (!orb.landed)
            {
                UpdateFlight(orb);
            }
            else
            {
                UpdateSplash(orb);
            }

            if (!orb.finished)
            {
                allFinished = false;
            }
        }


        if (allFinished)
        {
            Debug.Log(
                "[JelluOrb] 모든 구체 착지 완료",
                this
            );

            Cleanup();
        }
    }


    // =====================================================
    // 포물선 이동
    // =====================================================

    private void UpdateFlight(Orb orb)
    {
        orb.elapsed += Time.deltaTime;

        float t =
            Mathf.Clamp01(
                orb.elapsed / orb.duration
            );


        // Born → Idle

        if (!orb.idleStarted &&
            orb.elapsed >= orb.bornDuration)
        {
            orb.idleStarted = true;

            orb.visual.AnimationState.SetAnimation(
                0,
                idleAnimation,
                true
            );
        }


        Vector3 target = GetLandingPosition(orb);


        // 실제 발사 높이와 착지 높이에 대응하는 포물선
        // 최고점에서 수직 속도가 0이 된다.

        float peak =
            Mathf.Max(
                orb.start.y,
                target.y
            ) + Mathf.Max(0.001f, orb.height);

        float rise =
            Mathf.Sqrt(peak - orb.start.y);

        float fall =
            Mathf.Sqrt(peak - target.y);

        float apexTime =
            rise / (rise + fall);

        float curve =
            (rise + fall) * t - rise;


        Vector3 position =
            Vector3.Lerp(
                orb.start,
                target,
                t
            );

        position.y =
            peak - curve * curve;

        orb.visual.transform.position = position;


        // 상승 시 확대
        // 최고점 이후 착지 크기로 복원

        float scale;

        if (t < apexTime)
        {
            scale = Mathf.SmoothStep(
                startScale,
                apexScale,
                t / Mathf.Max(0.001f, apexTime)
            );
        }
        else
        {
            scale = Mathf.SmoothStep(
                apexScale,
                landingScale,
                (t - apexTime) /
                Mathf.Max(0.001f, 1f - apexTime)
            );
        }
        ApplyScale(orb, scale);


        if (t >= 1f)
        {
            BeginSplash(orb);
        }
    }


    // =====================================================
    // 착지
    // =====================================================

    private void BeginSplash(Orb orb)
    {
        orb.landed = true;

        orb.splashElapsed = 0f;
        orb.visual.transform.position =
            GetLandingPosition(orb);

        ApplyScale(orb, landingScale);


        // 기물보다 뒤쪽에 Splash 표시

        if (orb.renderer != null)
        {
            orb.renderer.sortingOrder =
                PieceManager.GetBattlePieceSortingOrder(
                    orb.position.x,
                    orb.position.y
                ) + splashSortingOffset;
        }


        var track =
            orb.visual.AnimationState.SetAnimation(
                0,
                splashAnimation,
                false
            );

        orb.splashDuration =
            track != null && track.Animation != null
                ? Mathf.Max(
                    0.01f,
                    track.Animation.Duration
                )
                : 0.01f;

        if (pieceSpawnNormalizedTime <= 0f)
        {
            SpawnPiece(orb);
        }
    }


    private void UpdateSplash(Orb orb)
    {
        orb.splashElapsed += Time.deltaTime;

        orb.visual.transform.position =
            GetLandingPosition(orb);

        float t =
            Mathf.Clamp01(
                orb.splashElapsed /
                orb.splashDuration
            );


        if (!orb.spawned &&
            t >= pieceSpawnNormalizedTime)
        {
            SpawnPiece(orb);
        }


        if (t >= 1f)
        {
            orb.finished = true;

            Destroy(orb.visual.gameObject);
        }
    }


    private void SpawnPiece(Orb orb)
    {
        if (orb.spawned)
        {
            return;
        }

        orb.spawned = true;

        if (!battle.SpawnPlannedBossPiece(
                owner,
                orb.data,
                orb.position))
        {
            Debug.LogWarning(
                $"[JelluOrb] 착지 기물 생성 실패 | " +
                $"{orb.position}",
                this
            );
        }
    }


    // =====================================================
    // 착지 위치
    // =====================================================

    private Vector3 GetLandingPosition(Orb orb)
    {
        Vector3 position =
            orb.tile.transform.position;

        Vector2 offset = landingOffset;


        // Splash 재생 중에만 추가 위치 보정

        if (orb.landed)
        {
            offset += splashOffset;
        }


        position += worldRoot.TransformVector(
            new Vector3(
                offset.x,
                offset.y,
                0f
            )
        );

        return position;
    }


    // =====================================================
    // Scale / Alpha
    // =====================================================

    private void ApplyScale(
        Orb orb,
        float scale)
    {
        orb.visual.transform.localScale =
            orb.prefabScale * orbScale * scale;
    }


    private void ApplyOrbColor(Orb orb)
    {
        if (orb == null ||
            orb.visual == null)
        {
            return;
        }

        var skeleton = orb.visual.Skeleton;

        if (skeleton == null)
        {
            return;
        }


        // =====================================================
        // 기물별 색상 적용
        // 기존 Spine 애니메이션의 투명도 유지
        // =====================================================

        if (usePieceColor)
        {
            Color tint = GetOrbColor(orb.data);

            Color finalColor = Color.Lerp(
                Color.white,
                tint,
                orbColorStrength
            );

            Color current = skeleton.GetColor();

            current.r = finalColor.r;
            current.g = finalColor.g;
            current.b = finalColor.b;

            skeleton.SetColor(current);
        }


        // =====================================================
        // 기존 Spine Material 밝기 조절
        // 원본 Material 및 Normal Map 유지
        // =====================================================

        ApplyOrbBrightness(orb);
    }


    private void ApplyOrbBrightness(Orb orb)
    {
        if (orb.renderer == null)
        {
            return;
        }

        SkeletonRenderer spineRenderer =
            orb.visual.GetComponent<SkeletonRenderer>();

        if (spineRenderer == null ||
            spineRenderer.SkeletonDataAsset == null ||
            spineRenderer.SkeletonDataAsset.atlasAssets == null)
        {
            return;
        }

        bool supportsBrightness = false;

        foreach (var atlas in
                 spineRenderer.SkeletonDataAsset.atlasAssets)
        {
            if (atlas == null)
            {
                continue;
            }

            foreach (Material material in atlas.Materials)
            {
                if (material == null)
                {
                    continue;
                }

                if (material.HasProperty(OrbBrightnessId))
                {
                    supportsBrightness = true;
                    break;
                }
            }

            if (supportsBrightness)
            {
                break;
            }
        }


        // 밝기 조절 미지원 시 기존 렌더링 유지

        if (!supportsBrightness)
        {
            return;
        }


        MaterialPropertyBlock block =
            new MaterialPropertyBlock();

        orb.renderer.GetPropertyBlock(block);

        block.SetFloat(
            OrbBrightnessId,
            orbBrightness
        );

        orb.renderer.SetPropertyBlock(block);
    }


    // =====================================================
    // Piece Color
    // =====================================================

    private Color GetOrbColor(PieceData data)
    {
        if (!usePieceColor || data == null)
        {
            return Color.white;
        }

        switch (data.pieceType)
        {
            case PieceType.Pawn:
                return pawnColor;

            case PieceType.King:
                return kingColor;

            case PieceType.Bishop:
                return bishopColor;

            case PieceType.Knight:
                return knightColor;

            case PieceType.Rook:
                return rookColor;

            default:
                return defaultColor;
        }
    }


    // =====================================================
    // 정리
    // =====================================================

    private void Cleanup()
    {
        foreach (Orb orb in orbs)
        {
            if (orb.visual != null)
            {
                Destroy(orb.visual.gameObject);
            }
        }

        orbs.Clear();

        running = false;

        owner = null;

        battle = null;

        worldRoot = null;
    }


    private void OnDisable()
    {
        Cleanup();
    }
}
