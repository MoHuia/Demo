using UnityEngine;

// 挂在含有 Animator 的模型子物体上，把动画本帧产生的根运动交给玩家脚本。
[RequireComponent(typeof(Animator))]
[DisallowMultipleComponent]
public class PlayerRootMotion : MonoBehaviour
{
    // 同一模型物体上的 Animator，根位移和根旋转从它读取。
    protected Animator m_animator;
    // 父层级的 Player，负责决定如何使用这一帧根运动。
    protected Player m_player;

    protected virtual void Awake()
    {
        m_animator = GetComponent<Animator>();
        m_player = GetComponentInParent<Player>();

        if (m_player == null)
        {
            Debug.LogError("根运动组件需要放在 Player 的模型子物体上", this);
            enabled = false;
        }
    }

    // 动画求值后回调，是否应用位移和旋转由玩家当前动作决定。
    protected virtual void OnAnimatorMove()
    {
        if (m_player == null || !m_player.isActiveAndEnabled) return;

        m_player.ApplyRootMotion(m_animator.deltaPosition, m_animator.deltaRotation);
    }
}
