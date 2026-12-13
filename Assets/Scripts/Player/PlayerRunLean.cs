using UnityEngine;

// 根据跑步时的转弯速度给骨骼追加侧倾。
[RequireComponent(typeof(Player))]
public class PlayerRunLean : MonoBehaviour
{
    // 要附加转弯倾斜的模型骨骼。
    [SerializeField] private Transform leanBone;
    // 全速向一侧转弯时可叠加的最大侧倾角。
    [SerializeField] private float maxLeanAngle = 15f;
    // 达到最大侧倾所需的偏航速度，单位度每秒。
    [SerializeField] private float fullLeanTurnSpeed = 180f;
    // 侧倾角向目标角度靠近的速度，单位度每秒。
    [SerializeField] private float leanSpeed = 90f;

    // 所属玩家，读取跑步状态并判断是否处于命中停顿。
    private Player m_player;
    // 上次记录的朝向，用来估算这一帧转过多少。
    private Vector3 m_previousForward;
    // 上次更新是否也在跑步，刚进入跑步时避免拿上一动作的转向估算侧倾。
    private bool m_wasRunning;
    // 当前实际叠加的侧倾角，会逐步跟到目标值。
    private float m_leanAngle;

    // 叠加侧倾之前保存的骨骼局部旋转，下次撤销侧倾时恢复。
    private Quaternion m_animationRotation;
    // 骨骼上是否仍有本脚本叠加的旋转。
    private bool m_leanApplied;

    private void Awake()
    {
        m_player = GetComponent<Player>();
    }

    private void OnEnable()
    {
        m_previousForward = transform.forward;
        m_wasRunning = false;
        m_leanAngle = 0f;
    }

    // 在本帧动画求值前撤销上帧倾斜，避免旋转逐帧累加。
    private void Update()
    {
        if (!m_player.isInHitStop)
        {
            RestoreAnimationPose();
        }
    }

    private void LateUpdate()
    {
        if (m_player.isInHitStop)
        {
            return;
        }

        Vector3 forward = transform.forward;
        bool running = m_player.states != null && m_player.states.current is RunPlayerState;

        float deltaTime = Time.deltaTime;
        float targetLean = 0f;

        if (running && m_wasRunning && deltaTime > 0f)
        {
            // 两帧朝向角度差除以帧间隔，得到每秒转过的角度，再映射到倾斜量。
            float yaw = Vector3.SignedAngle(m_previousForward, forward, Vector3.up);

            float turnSpeed = yaw / deltaTime;

            float strength = Mathf.Clamp(turnSpeed / Mathf.Max(1f, fullLeanTurnSpeed), -1f, 1f);

            targetLean = strength * maxLeanAngle;
        }

        m_previousForward = forward;
        m_wasRunning = running;

        if (!running || leanBone == null)
        {
            m_leanAngle = 0f;
            return;
        }

        m_leanAngle = Mathf.MoveTowards(
            m_leanAngle, targetLean, leanSpeed * deltaTime
        );

        // 保存动画姿势，再绕角色前向叠加倾斜。
        m_animationRotation = leanBone.localRotation;
        leanBone.rotation =
            Quaternion.AngleAxis(-m_leanAngle, forward) * leanBone.rotation;
        m_leanApplied = true;
    }

    private void OnDisable()
    {
        RestoreAnimationPose();
    }

    private void RestoreAnimationPose()
    {
        if (m_leanApplied && leanBone != null)
        {
            leanBone.localRotation = m_animationRotation;
        }

        m_leanApplied = false;
    }
}
