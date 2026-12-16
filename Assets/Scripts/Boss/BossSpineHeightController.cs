using Spine;
using Spine.Unity;
using UnityEngine;

// <변경부분>
// 보스 Spine 본체의 추가 상승 높이를 제어한다.
//
// Unity Transform은 지면 좌표를 담당하고,
// Spine의 BodyRoot Bone만 공중으로 상승시킨다.
//
// 기존 Spine 애니메이션의 Bone 움직임은 유지하며,
// Shadow Bone에는 추가 높이를 적용하지 않는다.

[DisallowMultipleComponent]
public class BossSpineHeightController : MonoBehaviour
{
    // =====================================================
    // References
    // =====================================================

    [Header("Spine")]

    [SerializeField]
    private SkeletonAnimation skeletonAnimation;


    // =====================================================
    // Bone Settings
    // =====================================================

    [Header("Bone Settings")]

    // <변경부분>
    // 보스 본체 전체를 제어하는 Spine Bone 이름.
    [SpineBone]
    [SerializeField]
    private string bodyRootBoneName = "BodyRoot";


    // =====================================================
    // Runtime
    // =====================================================

    private ISkeletonRenderer boundRenderer;

    private Bone modifiedBone;

    private float originalBoneX;
    private float originalBoneY;

    // Unity 월드 좌표 단위의 추가 상승 높이.
    private float currentHeight;

    public float CurrentHeight => currentHeight;


    private void Reset()
    {
        skeletonAnimation =
            GetComponent<SkeletonAnimation>();
    }

    private void OnDisable()
    {
        currentHeight = 0f;

        RestoreBonePose();

        UnbindRenderer();
    }


    // =====================================================
    // Initialization
    // =====================================================

    public bool TryPrepare()
    {
        if (!isActiveAndEnabled)
        {
            return false;
        }

        if (skeletonAnimation == null)
        {
            skeletonAnimation =
                GetComponent<SkeletonAnimation>();
        }

        if (skeletonAnimation == null)
        {
            return false;
        }

        skeletonAnimation.Initialize(false);

        Skeleton skeleton =
            skeletonAnimation.Skeleton;

        if (skeleton == null)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(
                bodyRootBoneName))
        {
            return false;
        }

        Bone bodyRootBone =
            skeleton.FindBone(bodyRootBoneName);

        if (bodyRootBone == null ||
            bodyRootBone.Parent == null)
        {
            Debug.LogWarning(
                $"[BossSpineHeight] Body Root Bone을 " +
                $"찾을 수 없거나 구조가 올바르지 않습니다: " +
                $"{bodyRootBoneName}",
                this
            );

            return false;
        }

        ISkeletonRenderer renderer =
            skeletonAnimation.Renderer;

        if (renderer == null)
        {
            return false;
        }

        if (boundRenderer != renderer)
        {
            UnbindRenderer();

            boundRenderer = renderer;

            // <변경부분>
            // Spine 4.3에서는 Bone 갱신 이벤트를
            // SkeletonRenderer에서 연결한다.

            boundRenderer.UpdateWorld +=
                ApplyBodyHeight;

            boundRenderer.UpdateComplete +=
                OnUpdateComplete;
        }

        return true;
    }

    private void UnbindRenderer()
    {
        if (boundRenderer == null)
        {
            return;
        }

        boundRenderer.UpdateWorld -=
            ApplyBodyHeight;

        boundRenderer.UpdateComplete -=
            OnUpdateComplete;

        boundRenderer = null;
    }


    // =====================================================
    // Height Control
    // =====================================================

    public void SetHeight(float height)
    {
        // <변경부분>
        // 실제 Transform은 이동시키지 않고
        // 본체에 적용할 추가 높이만 저장한다.

        currentHeight = Mathf.Max(0f, height);
    }

    public void ResetHeight()
    {
        currentHeight = 0f;

        RestoreBonePose();
    }


    // =====================================================
    // Apply Body Height
    // =====================================================

    private void ApplyBodyHeight(
        ISkeletonRenderer renderer)
    {
        // <변경부분>
        // 이전에 적용한 임시 좌표가 남아 있다면
        // 먼저 복구하여 높이가 누적되지 않도록 한다.
        RestoreBonePose();

        if (currentHeight <= 0f ||
            skeletonAnimation == null)
        {
            return;
        }

        Skeleton skeleton =
            skeletonAnimation.Skeleton;

        if (skeleton == null)
        {
            return;
        }

        Bone bodyRootBone =
            skeleton.FindBone(bodyRootBoneName);

        if (bodyRootBone == null ||
            bodyRootBone.Parent == null)
        {
            return;
        }

        // <변경부분>
        // Unity 월드 좌표의 상승 높이를
        // Spine Skeleton 기준 좌표로 변환한다.
        //
        // Prefab의 Transform Scale과 Rotation을
        // 고려하여 실제 월드 상승 높이를 유지한다.

        Vector3 skeletonOffset =
            skeletonAnimation.transform
                .InverseTransformVector(
                    Vector3.up * currentHeight
                );

        BonePose parentPose =
            bodyRootBone.Parent.AppliedPose;

        float determinant =
            parentPose.A * parentPose.D -
            parentPose.B * parentPose.C;

        if (Mathf.Abs(determinant) <= 0.000001f)
        {
            return;
        }

        // <변경부분>
        // Skeleton 기준의 이동량을
        // BodyRoot의 부모 Bone 기준 좌표로 변환한다.

        float localOffsetX =
            (
                parentPose.D * skeletonOffset.x -
                parentPose.B * skeletonOffset.y
            ) / determinant;

        float localOffsetY =
            (
                parentPose.A * skeletonOffset.y -
                parentPose.C * skeletonOffset.x
            ) / determinant;

        // <변경부분>
        // 현재 Spine 애니메이션이 적용한
        // 원래 Bone 좌표를 보존한다.

        modifiedBone = bodyRootBone;

        originalBoneX = bodyRootBone.Pose.X;
        originalBoneY = bodyRootBone.Pose.Y;

        // 기존 애니메이션 좌표에
        // Unity의 추가 상승 높이만 더한다.

        bodyRootBone.Pose.X =
            originalBoneX + localOffsetX;

        bodyRootBone.Pose.Y =
            originalBoneY + localOffsetY;
    }


    // =====================================================
    // Restore Original Pose
    // =====================================================

    private void OnUpdateComplete(
        ISkeletonRenderer renderer)
    {
        // <변경부분>
        // 월드 좌표 계산이 완료된 뒤
        // 애니메이션의 원래 로컬 Pose를 복구한다.
        //
        // 다음 프레임에 높이가 중복 적용되는 것을
        // 방지한다.

        RestoreBonePose();
    }

    private void RestoreBonePose()
    {
        if (modifiedBone == null)
        {
            return;
        }

        modifiedBone.Pose.X = originalBoneX;
        modifiedBone.Pose.Y = originalBoneY;

        modifiedBone = null;
    }
}
