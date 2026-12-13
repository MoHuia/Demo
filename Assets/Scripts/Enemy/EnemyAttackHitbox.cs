using System;
using UnityEngine;

// 存放敌人的攻击配置，并提供扇形、圆柱和扫掠球的空间接触检测。
public class EnemyAttackHitbox : MonoBehaviour
{
    // 两次采样点的平方距离超过这个阈值才用扫掠胶囊，否则查单个球。
    private const float k_MinSweepDistanceSquared = 1f / 1_000_000;

    // 未配置招式序列时，默认攻击的判定起点，单位为动画秒。
    [SerializeField, Min(0f)] private float hitTime = 1f;
    // 默认攻击未指定攻击挂点时，相对于敌人根节点的球心。
    [SerializeField] private Vector3 localCenter = new Vector3(0f, 1.2f, 2f);
    // 默认攻击不走挂点时的范围半径。
    [SerializeField, Min(0.01f)] private float radius = 0.9f;
    // 默认招式单次命中的伤害。
    [SerializeField, Min(1)] private int damage = 15;
    // 默认攻击击中后是否让玩家进入击飞受击。
    [SerializeField] private bool launchOnHit;
    // 可选的默认攻击挂点。设置后判定中心跟着动画移动。
    [SerializeField] private Transform strikePoint;
    // 使用默认挂点时，攻击扫掠球的半径。
    [SerializeField, Min(0.01f)] private float strikeRadius = 0.4f;
    // 使用默认挂点时，扫掠判定保持开启的动画秒数。
    [SerializeField, Min(0.01f)] private float hitWindow = 0.12f;

    // 在 Inspector 按顺序配置的招式列表，敌人通过索引循环取用。
    [SerializeField] private Attack[] attackSequence;

    [Serializable]
    // 一招的完整配置，包含要播的动画、伤害时点、闪避探测、转向和冲撞分支。
    internal sealed class Attack
    {
        // 该招式起手时播放的基础层状态名，播放时会补上 Base Layer 前缀。
        public string stateName;
        // 这一招会依次检查的伤害点或持续判定窗口。
        public HitWindow[] hits;
        // 独立于扣血的极限闪避探测窗口。配置后由这些窗口触发极限闪避。
        public DetectionWindow[] detections;
        // 供攻击状态按动画进度查转向倍率的区间列表。
        public AimWindow[] aimWindows;
        // 跟动作进度走的震动时点，挥空时也能播放。
        public ActionShake[] actionShakes;
        // 停止向目标靠近的配置帧。为 0 时交给状态根据首个命中时点计算。
        [Min(0)] public int aimUntilFrame;
        // 开启时只瞄准，不在起手窗口向目标补距离。
        public bool aimInPlace;
        // 允许提早结束攻击状态的配置帧。为 0 时等待动画播完。
        [Min(0)] public int finishFrame;
        // 冲撞触及玩家后要切入的动画分支。配了它才有这条分支。
        public string hitTargetState;
        // 冲撞撞上环境时切入的动画名。
        public string hitWallState;
        // 可选的撞墙后收尾动画。
        public string hitWallEndState;
    }

    [Serializable]
    // 在指定动画帧区间内插值转向倍率，区间外输出 0。
    internal sealed class AimWindow
    {
        // 转向窗口起点，包含这一帧。
        public float startFrame;
        // 转向窗口终点，到达这一帧就退出窗口。
        public float endFrame;
        // 刚进入转向窗口时使用的转向倍率。
        public float startSpeed;
        // 接近窗口终点时趋近的转向倍率。
        public float endSpeed;

        internal float GetSpeed(float frame)
        {
            return frame >= startFrame && frame < endFrame
                ? Mathf.Lerp(startSpeed, endSpeed, Mathf.InverseLerp(startFrame, endFrame, frame))
                : 0f;
        }
    }

    [Serializable]
    // 用于判定极限闪避的探测范围和时间段，伤害配置另见 HitWindow。
    internal sealed class DetectionWindow
    {
        // 极限闪避探测开始的配置帧，按 60 帧每秒换算。
        public int frame;
        // 探测从开始算起保持有效的动画秒数。
        public float duration;
        // 探测体中心相对于敌人根节点的偏移。
        public Vector3 offset;
        // 极限闪避探测的水平半径。
        public float radius;
        // 探测体完整高度，校验时在中心上下各取一半。
        public float height;
        // 探测扇形的完整夹角。角度为 0 或正好覆盖整圈时用圆形范围。
        public float angle;
    }

    [Serializable]
    // 由敌人动作时间触发的镜头震动，挥空时也可以播放。
    internal sealed class ActionShake
    {
        // 该动作震动应该触发的配置帧。
        [Min(0)] public int frame;
        // 镜头组件读取的震动参数，例如幅度、频率和时长。
        public CombatCameraShakeSettings settings;
    }

    [Serializable]
    // attackFrame 大于 0 时按单个配置帧查圆柱或扇形，否则在秒数窗口里用攻击点扫掠。
    internal sealed class HitWindow
    {
        // 扫掠命中窗口从哪个动画时刻开始，单位为秒。
        [Min(0f)] public float start;
        // 扫掠判定保持开启的动画秒数，单配置帧判定不使用它。
        [Min(0.01f)] public float duration;
        // 大于 0 时改走单帧圆柱或扇形判定。为 0 时走 start 和 duration 指定的扫掠窗口。
        [Min(0)] public int attackFrame;
        // 单帧判定体的完整高度。
        [Min(0f)] public float cylinderHeight;
        // 单帧判定扇形的完整夹角，0 或 360 度代表整圈。
        [Range(0f, 360f)] public float sectorAngle;
        // 第一攻击点的骨骼或挂点；缺省时以敌人根节点为基准。
        public Transform point;
        // 可选的第二攻击点，扫掠任意一侧接触都能触发这一击。
        public Transform secondPoint;
        // 相对当前命中挂点的局部判定中心偏移。
        public Vector3 offset;
        // 扫掠球半径，或单帧圆柱和扇形的水平半径。
        [Min(0.01f)] public float radius;
        // 这一条命中配置实际交给玩家的扣血量。
        [Min(1)] public int damage;
        // 命中是否采用击飞受击，优先级高于重击。
        public bool launch;
        // 未配置击飞时，决定采用重击还是轻击反应。
        public bool heavyReaction;
        // 把 Inspector 的两个布尔选项归一为玩家可以处理的受击类型。
        internal PlayerHitReaction reaction => launch ? PlayerHitReaction.Launch :
            heavyReaction ? PlayerHitReaction.Heavy : PlayerHitReaction.Light;
        // 该击的默认停顿时长，按每秒 60 个配置帧换算。
        [Min(0)] public int hitStopFrames;
        // 成功扣血后播放的命中声音。
        public AudioClip impactAudio;
        // 本招已经打中过轻击时，后续轻击可用的停顿帧数；为 0 时仍用默认值。
        [Min(0)] public int followUpHitStopFrames;
        // 实际造成伤害后追加的镜头震动。
        public CombatCameraShakeSettings hitShake;
    }

    // 按 Inspector 中的配置顺序循环出招。没有配置序列时构造默认攻击。
    internal Attack GetAttack(ref int nextIndex)
    {
        if (attackSequence == null || attackSequence.Length == 0)
        {
            return new Attack
            {
                stateName = "Attack01",
                hits = new[] { new HitWindow
                {
                    start = hitTime, duration = strikePoint != null ? hitWindow : float.PositiveInfinity,
                    point = strikePoint, offset = strikePoint != null ? Vector3.zero : localCenter,
                    radius = strikePoint != null ? strikeRadius : radius, damage = damage, launch = launchOnHit
                } }
            };
        }

        Attack attack = attackSequence[nextIndex];
        nextIndex = (nextIndex + 1) % attackSequence.Length;
        return attack;
    }

    // 把局部判定偏移转成世界坐标，可跟随配置好的武器或骨骼挂点。
    internal Vector3 GetCenter(HitWindow hit, Transform point) =>
        (point != null ? point : transform).TransformPoint(hit.offset);

    internal bool CheckCylinderContact(Player target, HitWindow hit)
    {
        return target.controller.enabled && CheckCylinderContact(target.controller.bounds, hit);
    }

    internal bool CheckCylinderContact(Bounds bounds, HitWindow hit)
    {
        return CheckSectorContact(bounds, GetCenter(hit, hit.point), hit.radius, hit.cylinderHeight, hit.sectorAngle);
    }

    internal bool CheckSectorContact(Player target, Vector3 center, float radius, float height, float angle)
    {
        return target.controller.enabled && CheckSectorContact(target.controller.bounds, center, radius, height, angle);
    }

    internal bool CheckSectorContact(Bounds targetBounds, Vector3 center, float radius, float height, float angle)
    {
        // 先判断竖直重叠，再判断水平距离是否在扇形半径加玩家胶囊半径内。
        float halfHeight = height * 0.5f;
        if (targetBounds.min.y > center.y + halfHeight || targetBounds.max.y < center.y - halfHeight)
        {
            return false;
        }

        Vector3 horizontal = targetBounds.center - center;
        horizontal.y = 0f;
        float capsuleRadius = targetBounds.extents.x;
        float reach = radius + capsuleRadius;
        if (horizontal.sqrMagnitude > reach * reach)
        {
            return false;
        }

        float outsideAngle = Vector3.Angle(transform.forward, horizontal) - angle * 0.5f;
        if (angle <= 0f || angle >= 360f || outsideAngle <= 0f)
        {
            return true;
        }

        // 玩家中心超出扇形角度时，比较胶囊外缘能否碰到最近的扇形边。
        float distance = horizontal.magnitude;
        float projection = distance * Mathf.Cos(outsideAngle * Mathf.Deg2Rad);
        float closest = Mathf.Clamp(projection, 0f, radius);
        float separationSquared = distance * distance + closest * closest - 2f * projection * closest;
        return separationSquared <= capsuleRadius * capsuleRadius;
    }

    // 用闪避开始的 Bounds 近似一个胶囊，判断刚才的扫掠本来能不能打到这个位置。
    internal static bool CheckDodgeOrigin(Bounds bounds, Vector3 previousCenter, Vector3 center, float radius)
    {
        float capsuleRadius = bounds.extents.x;
        float segmentHeight = Mathf.Max(0f, bounds.extents.y - capsuleRadius);
        Vector3 delta = center - previousCenter;
        float horizontalLength = delta.x * delta.x + delta.z * delta.z;
        Vector3 toBounds = bounds.center - previousCenter;
        // 把闪避起点投到扫掠路径上，进度限制在 0 到 1，所以取到的是线段上的点。
        float progress = horizontalLength > k_MinSweepDistanceSquared
            ? Mathf.Clamp01((toBounds.x * delta.x + toBounds.z * delta.z) / horizontalLength)
            : 1f;
        Vector3 separation = previousCenter + delta * progress - bounds.center;
        // 纵向高度落在玩家胶囊的中间线段内时，纵向距离视为 0，只需再比较两边半径。
        separation.y = Mathf.Max(0f, Mathf.Abs(separation.y) - segmentHeight);
        float reach = radius + capsuleRadius;
        return separation.sqrMagnitude <= reach * reach;
    }

    internal bool CheckContact(Player target, Vector3 previousCenter, Vector3 center, float hitRadius)
    {
        int targetLayer = 1 << target.controller.gameObject.layer;

        // 攻击点两帧之间有移动时沿这段路径查胶囊，避免快速挥击从玩家两侧直接跨过去。
        Collider[] hits = (previousCenter - center).sqrMagnitude > k_MinSweepDistanceSquared
            ? Physics.OverlapCapsule(previousCenter, center, hitRadius, targetLayer, QueryTriggerInteraction.Ignore)
            : Physics.OverlapSphere(center, hitRadius, targetLayer, QueryTriggerInteraction.Ignore);

        foreach (var collider in hits)
        {
            if (collider == target.controller)
            {
                return true;
            }
        }

        return false;
    }

    // 在场景视图显示当前判定体与闪避探测范围，方便观察攻击配置。
    private void OnDrawGizmosSelected()
    {
        var attack = GetComponent<Enemy>()?.states?.current as AttackEnemyState;
        if (attack == null)
        {
            return;
        }

        var hit = attack.activeHit ?? attack.nextHit;
        if (hit != null)
        {
            Gizmos.color = new Color(1f, 0.5f, 0f);
            Vector3 center = GetCenter(hit, hit.point);
            if (hit.attackFrame > 0)
            {
                DrawSector(center, hit.radius, hit.cylinderHeight, hit.sectorAngle);
            }
            else
            {
                Gizmos.DrawWireSphere(center, hit.radius);
                if (hit.secondPoint != null)
                {
                    Gizmos.DrawWireSphere(GetCenter(hit, hit.secondPoint), hit.radius);
                }
            }
        }

        var probe = attack.activeDetection;
        if (probe != null)
        {
            Gizmos.color = attack.detectedTarget ? Color.green : Color.cyan;
            DrawSector(transform.TransformPoint(probe.offset), probe.radius, probe.height, probe.angle);
        }
    }

    private void DrawSector(Vector3 center, float radius, float height, float angle)
    {
        // 编辑器绘制判定范围时，用 32 段直线近似弧线。
        const int segments = 32;
        bool fullCircle = angle <= 0f || angle >= 360f;
        float span = fullCircle ? 360f : angle;
        Vector3 up = Vector3.up * (height * 0.5f);
        Vector3 previous = Vector3.zero;
        for (int i = 0; i <= segments; i++)
        {
            Vector3 edge = center + Quaternion.AngleAxis(span * (i / (float)segments - 0.5f), Vector3.up) *
                transform.forward * radius;
            if (i > 0)
            {
                Gizmos.DrawLine(previous + up, edge + up);
                Gizmos.DrawLine(previous - up, edge - up);
            }
            if (i % 8 == 0)
            {
                Gizmos.DrawLine(edge - up, edge + up);
            }
            if (!fullCircle && (i == 0 || i == segments))
            {
                Gizmos.DrawLine(center + up, edge + up);
                Gizmos.DrawLine(center - up, edge - up);
            }
            previous = edge;
        }
    }
}
