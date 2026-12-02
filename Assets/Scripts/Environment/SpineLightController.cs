using Spine;
using Spine.Unity;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class SpineLightController : MonoBehaviour
{
    [Header("Spine")]
    [SerializeField]
    private SkeletonRenderer skeletonRenderer;

    [SpineSlot]
    [SerializeField]
    private string controlSlotName;


    [System.Serializable]
    private class LightTarget
    {
        [SerializeField]
        private Light2D light;

        [SerializeField, Min(0f)]
        private float maxIntensity = 1f;


        public Light2D Light =>
            light;

        public float MaxIntensity =>
            maxIntensity;
    }


    [Header("Light")]
    [SerializeField]
    private LightTarget[] targetLights;

    [SerializeField]
    private bool setIntensityToZeroOnDisable = true;


    private Slot controlSlot;

    private bool hasWarnedMissingRenderer;
    private bool hasWarnedMissingLights;
    private bool hasWarnedMissingSlot;


    private void Awake()
    {
        ResolveReferences();
    }


    private void OnEnable()
    {
        ResolveReferences();

        SubscribeCallbacks();

        CacheControlSlot();

        ApplyCurrentSlotAlpha();
    }


    // <변경부분>
    // Spine 자체 애니메이션 외에도 외부 등장 연출에서
    // Skeleton 전체 Alpha를 변경할 수 있다.
    //
    // UpdateComplete 이후에 Alpha가 변경되는 경우에도
    // 실제 렌더링 전에 조명 밝기를 다시 동기화한다.
    private void LateUpdate()
    {
        if (controlSlot == null)
        {
            CacheControlSlot();
        }

        ApplyCurrentSlotAlpha();
    }


    private void OnDisable()
    {
        UnsubscribeCallbacks();

        controlSlot = null;

        if (setIntensityToZeroOnDisable)
        {
            ApplyIntensityToTargetLights(
                0f
            );
        }
    }


    private void ResolveReferences()
    {
        if (skeletonRenderer == null)
        {
            skeletonRenderer =
                GetComponent<SkeletonRenderer>();

            if (skeletonRenderer == null)
            {
                skeletonRenderer =
                    GetComponentInParent<SkeletonRenderer>();
            }
        }


        if (skeletonRenderer == null &&
    hasWarnedMissingRenderer == false)
        {
            hasWarnedMissingRenderer = true;

            Debug.LogWarning(
                "[SpineLightController] SkeletonRenderer was not found.",
                this
            );
        }


        bool hasValidTargetLight = false;
        bool hasMissingTargetLight = false;


        if (targetLights == null ||
            targetLights.Length == 0)
        {
            hasMissingTargetLight = true;
        }
        else
        {
            for (int i = 0;
                 i < targetLights.Length;
                 i++)
            {
                LightTarget lightTarget =
                    targetLights[i];


                if (lightTarget == null ||
                    lightTarget.Light == null)
                {
                    hasMissingTargetLight = true;

                    continue;
                }


                hasValidTargetLight = true;
            }
        }


        if ((hasValidTargetLight == false ||
             hasMissingTargetLight) &&
            hasWarnedMissingLights == false)
        {
            hasWarnedMissingLights = true;

            Debug.LogWarning(
                "[SpineLightController] One or more Target Light2D references are missing.",
                this
            );
        }
    }


    private void SubscribeCallbacks()
    {
        if (skeletonRenderer == null)
        {
            return;
        }


        // Prevent duplicate subscription.
        skeletonRenderer.OnRebuild -=
            HandleSkeletonRebuild;

        skeletonRenderer.UpdateComplete -=
            HandleSkeletonUpdateComplete;


        skeletonRenderer.OnRebuild +=
            HandleSkeletonRebuild;

        skeletonRenderer.UpdateComplete +=
            HandleSkeletonUpdateComplete;
    }


    private void UnsubscribeCallbacks()
    {
        if (skeletonRenderer == null)
        {
            return;
        }


        skeletonRenderer.OnRebuild -=
            HandleSkeletonRebuild;

        skeletonRenderer.UpdateComplete -=
            HandleSkeletonUpdateComplete;
    }


    private void HandleSkeletonRebuild(
        ISkeletonRenderer renderer)
    {
        controlSlot = null;

        hasWarnedMissingSlot = false;

        CacheControlSlot();

        ApplyCurrentSlotAlpha();
    }


    private void HandleSkeletonUpdateComplete(
        ISkeletonRenderer renderer)
    {
        if (controlSlot == null)
        {
            CacheControlSlot();
        }


        ApplyCurrentSlotAlpha();
    }


    private void CacheControlSlot()
    {
        if (skeletonRenderer == null ||
            skeletonRenderer.Skeleton == null)
        {
            return;
        }


        if (string.IsNullOrWhiteSpace(
                controlSlotName))
        {
            return;
        }


        controlSlot =
            skeletonRenderer.Skeleton.FindSlot(
                controlSlotName
            );


        if (controlSlot == null &&
            hasWarnedMissingSlot == false)
        {
            hasWarnedMissingSlot = true;

            Debug.LogWarning(
                "[SpineLightController] Spine Slot was not found: " +
                controlSlotName,
                this
            );
        }
    }


    private void ApplyCurrentSlotAlpha()
    {
        // <변경부분>
        // Skeleton 또는 지정 슬롯을 찾을 수 없다면
        // 이전 조명 밝기가 남지 않도록 0으로 처리한다.
        if (skeletonRenderer == null ||
            skeletonRenderer.Skeleton == null ||
            controlSlot == null)
        {
            ApplyIntensityToTargetLights(0f);
            return;
        }


        // 기존 기능 유지:
        // Inspector에서 지정한 Spine 슬롯의 Alpha.
        UnityEngine.Color slotColor =
            controlSlot.AppliedPose.GetColor();

        float slotAlpha =
            Mathf.Clamp01(
                slotColor.a
            );


        // <변경부분>
        // Battle / EventScene 등장 연출이 변경하는
        // Skeleton 전체 Alpha도 반영한다.
        UnityEngine.Color skeletonColor =
            skeletonRenderer.Skeleton.GetColor();

        float skeletonAlpha =
            Mathf.Clamp01(
                skeletonColor.a
            );


        // <변경부분>
        // 슬롯과 Skeleton이 모두 표시되는 비율만큼
        // Light2D 밝기를 조절한다.
        float finalAlpha =
            slotAlpha * skeletonAlpha;

        ApplyIntensityToTargetLights(
            finalAlpha
        );
    }

    private void ApplyIntensityToTargetLights(
        float slotAlpha)
    {
        if (targetLights == null)
        {
            return;
        }


        slotAlpha =
            Mathf.Clamp01(
                slotAlpha
            );


        for (int i = 0;
             i < targetLights.Length;
             i++)
        {
            LightTarget lightTarget =
                targetLights[i];


            if (lightTarget == null ||
                lightTarget.Light == null)
            {
                continue;
            }


            lightTarget.Light.intensity =
                slotAlpha *
                lightTarget.MaxIntensity;
        }
    }
}
