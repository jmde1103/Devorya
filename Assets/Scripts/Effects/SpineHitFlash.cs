using UnityEngine;
using Spine.Unity;

[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public class SpineHitFlash : MonoBehaviour
{
    [Header("Hit Flash Settings")]

    [SerializeField]
    private bool enableHitFlash = true;

    [SerializeField]
    private Color flashColor = Color.white;

    [SerializeField, Range(0f, 1f)]
    private float flashStrength = 0.85f;

    [SerializeField, Min(0f)]
    private float holdDuration = 0.08f;

    [SerializeField, Min(0f)]
    private float fadeDuration = 0.12f;

    [SerializeField]
    private bool useUnscaledTime = true;


    [Header("Renderer")]

    [SerializeField]
    private MeshRenderer targetRenderer;

    [SerializeField]
    private Shader flashShader;


    private MeshFilter sourceFilter;

    private MeshFilter flashFilter;

    private MeshRenderer flashRenderer;

    private Material flashMaterial;

    private GameObject flashObject;

    private MaterialPropertyBlock block;

    private float elapsed;

    private bool playing;

    private int startFrame;


    private static readonly int MainTexId =
        Shader.PropertyToID("_MainTex");

    private static readonly int FlashColorId =
        Shader.PropertyToID("_FlashColor");


    private bool Prepare()
    {
        if (targetRenderer == null)
        {
            SkeletonRenderer spine =
                GetComponentInChildren<SkeletonRenderer>(true);

            if (spine != null)
            {
                targetRenderer =
                    spine.GetComponent<MeshRenderer>();
            }
        }

        if (targetRenderer == null)
        {
            Debug.LogWarning(
                "[HitFlash] 대상 Renderer가 없습니다.",
                this
            );

            return false;
        }

        sourceFilter =
            targetRenderer.GetComponent<MeshFilter>();

        if (sourceFilter == null)
            return false;

        if (flashShader == null)
        {
            flashShader =
                Shader.Find("Devorya/SpineHitFlash");
        }

        if (flashShader == null ||
            !flashShader.isSupported)
        {
            Debug.LogWarning(
                "[HitFlash] 전용 셰이더를 확인하세요.",
                this
            );

            return false;
        }

        if (flashRenderer != null)
            return true;


        // 원본 Spine 메시는 그대로 공유한다.

        flashObject =
            new GameObject("SpineHitFlash_Overlay");

        flashObject.layer =
            targetRenderer.gameObject.layer;

        flashObject.transform.SetParent(
            targetRenderer.transform,
            false
        );

        flashFilter =
            flashObject.AddComponent<MeshFilter>();

        flashRenderer =
            flashObject.AddComponent<MeshRenderer>();

        flashRenderer.enabled = false;

        flashRenderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        flashRenderer.receiveShadows = false;

        flashMaterial =
            new Material(flashShader);

        flashMaterial.name =
            "Spine Hit Flash Runtime";

        flashRenderer.sharedMaterial =
            flashMaterial;

        block = new MaterialPropertyBlock();

        return true;
    }


    [ContextMenu("Test Hit Flash")]
    public void PlayFlash()
    {
        if (!Application.isPlaying ||
            !enableHitFlash ||
            !isActiveAndEnabled)
        {
            return;
        }

        if (!Prepare())
            return;

        elapsed = 0f;

        startFrame = Time.frameCount;

        playing = true;

        RenderFlash(flashStrength);
    }


    private void LateUpdate()
    {
        if (!playing)
            return;

        if (targetRenderer == null ||
            sourceFilter == null ||
            flashRenderer == null)
        {
            StopFlash();
            return;
        }

        if (Time.frameCount != startFrame)
        {
            elapsed += useUnscaledTime
                ? Time.unscaledDeltaTime
                : Time.deltaTime;
        }

        if (elapsed < holdDuration)
        {
            RenderFlash(flashStrength);
            return;
        }

        if (fadeDuration <= 0f ||
            elapsed >= holdDuration + fadeDuration)
        {
            StopFlash();
            return;
        }

        float t =
            Mathf.Clamp01(
                (elapsed - holdDuration) /
                fadeDuration
            );

        float strength =
            Mathf.SmoothStep(
                flashStrength,
                0f,
                t
            );

        RenderFlash(strength);
    }


    private void RenderFlash(float strength)
    {
        if (flashRenderer == null ||
            targetRenderer == null)
        {
            return;
        }

        if (!targetRenderer.enabled ||
            sourceFilter.sharedMesh == null)
        {
            flashRenderer.enabled = false;
            return;
        }

        Material sourceMaterial =
            targetRenderer.sharedMaterial;

        if (sourceMaterial == null ||
            sourceMaterial.mainTexture == null)
        {
            flashRenderer.enabled = false;
            return;
        }


        // Spine이 매 프레임 갱신하는 메시를 공유한다.

        flashFilter.sharedMesh =
            sourceFilter.sharedMesh;

        flashRenderer.sortingLayerID =
            targetRenderer.sortingLayerID;

        flashRenderer.sortingOrder =
            targetRenderer.sortingOrder + 1;

        flashRenderer.gameObject.layer =
            targetRenderer.gameObject.layer;


        Color color = flashColor;

        color.a *= strength;

        block.Clear();

        block.SetTexture(
            MainTexId,
            sourceMaterial.mainTexture
        );

        block.SetColor(
            FlashColorId,
            color
        );

        flashRenderer.SetPropertyBlock(block);

        flashRenderer.enabled = true;
    }


    private void StopFlash()
    {
        playing = false;

        if (flashRenderer != null)
        {
            flashRenderer.enabled = false;
        }
    }


    private void OnDisable()
    {
        StopFlash();
    }


    private void OnDestroy()
    {
        if (flashMaterial != null)
        {
            Destroy(flashMaterial);
        }

        if (flashObject != null)
        {
            Destroy(flashObject);
        }
    }
}