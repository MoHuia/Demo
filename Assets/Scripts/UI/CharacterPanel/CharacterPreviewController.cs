using UnityEngine;

// 展示动作与机位只在这里维护，分页只传入目标页
public sealed class CharacterPreviewController : MonoBehaviour
{
    [System.Serializable]
    private struct CameraPose
    {
        // offset 使用相机自身坐标，转动镜头时位置也绕角色一起转动
        public Vector3 offset;
        public Vector3 eulerAngles;
        public float fieldOfView;
        public float lensShiftX;
    }

    [SerializeField] private Animator previewAnimator;
    [SerializeField] private Camera previewCamera;
    [SerializeField, Min(0.01f)] private float cameraBlendDuration = 0.66f;
    [SerializeField] private CameraPose[] cameraPoses;

    private static readonly int FromPage = Animator.StringToHash("Int_DSE_From");
    private static readonly int ToPage = Animator.StringToHash("Int_DSE_To");
    private static readonly int SwitchPose = Animator.StringToHash("Trigger_DSE");
    private static readonly int[] PoseStates =
    {
        Animator.StringToHash("Base Layer.Detail"),
        Animator.StringToHash("Base Layer.Skill"),
        Animator.StringToHash("Base Layer.Equipment")
    };

    private CameraPose m_from;
    private CameraPose m_current;
    // requested 是按钮最新选择，target 是已经实际启动动作的目标页
    private int m_requestedPage;
    private int m_targetPage;
    private float m_elapsed;
    private bool m_switching;

    public bool IsTransitioning => m_switching;

    public void ResetToBasic()
    {
        m_requestedPage = m_targetPage = 0;
        m_switching = false;
        m_elapsed = cameraBlendDuration;
        if (cameraPoses == null || cameraPoses.Length != 3) return;
        m_current = cameraPoses[0];
        ApplyCamera();
        if (previewAnimator == null || !previewAnimator.isActiveAndEnabled) return;
        previewAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        previewAnimator.ResetTrigger(SwitchPose);
        previewAnimator.SetInteger(FromPage, 0);
        previewAnimator.SetInteger(ToPage, 0);
        previewAnimator.Play(PoseStates[0], 0, 0f);
        previewAnimator.Update(0f);
    }

    public void ShowPage(int page)
    {
        if (!isActiveAndEnabled || page < 0 || page >= 3 ||
            cameraPoses == null || cameraPoses.Length != 3 || page == m_requestedPage) return;
        m_requestedPage = page;
        m_switching = true;
    }

    private void BeginPageTransition()
    {
        if (previewAnimator != null && previewAnimator.isActiveAndEnabled)
        {
            // 来源取已经启动的目标页，反向点击也走对应的返回动作
            previewAnimator.SetInteger(FromPage, m_targetPage);
            previewAnimator.SetInteger(ToPage, m_requestedPage);
            previewAnimator.ResetTrigger(SwitchPose);
            previewAnimator.SetTrigger(SwitchPose);
        }
        m_targetPage = m_requestedPage;
        // 中途改向从当前镜头继续，避免先跳到旧终点
        m_from = m_current;
        m_elapsed = 0f;
    }

    private void LateUpdate()
    {
        if (!m_switching) return;
        bool animatorActive = previewAnimator != null && previewAnimator.isActiveAndEnabled;
        // 同一帧的连点合并为最后一次，短暂混合结束后再消费新的请求
        // 不必等待整段展示动作播完，按钮仍可在动作中途改向
        if (m_requestedPage != m_targetPage && (!animatorActive || !previewAnimator.IsInTransition(0)))
            BeginPageTransition();

        float duration = Mathf.Max(0.01f, cameraBlendDuration);
        m_elapsed = Mathf.Min(m_elapsed + Time.unscaledDeltaTime, duration);
        // 原版 Default_ClampAuto 的两端切线都为零，对应 SmoothStep
        float progress = Mathf.SmoothStep(0f, 1f, m_elapsed / duration);
        CameraPose target = cameraPoses[m_targetPage];
        m_current.offset = Vector3.Lerp(m_from.offset, target.offset, progress);
        // 分别控制转向、俯仰和倾斜，避免整体三维插值让画面中途额外歪斜
        // LerpAngle 仍会处理角度跨越 360 的情况
        m_current.eulerAngles = new Vector3(
            Mathf.LerpAngle(m_from.eulerAngles.x, target.eulerAngles.x, progress),
            Mathf.LerpAngle(m_from.eulerAngles.y, target.eulerAngles.y, progress),
            Mathf.LerpAngle(m_from.eulerAngles.z, target.eulerAngles.z, progress));
        m_current.lensShiftX = Mathf.Lerp(m_from.lensShiftX, target.lensShiftX, progress);
        m_current.fieldOfView = Mathf.Lerp(m_from.fieldOfView, target.fieldOfView, progress);
        ApplyCamera();

        bool poseReady = !animatorActive ||
            (!previewAnimator.IsInTransition(0) &&
             previewAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash == PoseStates[m_targetPage]);
        if (m_requestedPage == m_targetPage && progress >= 1f && poseReady)
        {
            m_switching = false;
        }
    }

    private void ApplyCamera()
    {
        if (previewCamera == null) return;
        Quaternion rotation = Quaternion.Euler(m_current.eulerAngles);
        previewCamera.transform.localPosition = rotation * m_current.offset;
        previewCamera.transform.localRotation = rotation;
        if (m_current.fieldOfView > 0f) previewCamera.fieldOfView = m_current.fieldOfView;
        Vector2 lensShift = previewCamera.lensShift;
        lensShift.x = m_current.lensShiftX;
        previewCamera.lensShift = lensShift;
    }

    private void OnDisable()
    {
        m_switching = false;
        m_requestedPage = m_targetPage;
        if (previewAnimator != null) previewAnimator.ResetTrigger(SwitchPose);
    }
}
