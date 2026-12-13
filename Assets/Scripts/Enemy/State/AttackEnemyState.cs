using UnityEngine;

// 负责敌人出招时序。Update 处理朝向与收招，Enemy.LateUpdate 移完后才调用 CheckContact 做接触和伤害。
public class AttackEnemyState : EnemyState
{
    // 统一把招式配置帧换算成动画秒数。
    private const float k_FramesPerSecond = 60f;
    // 冲撞开始测试能否切入命中分支的配置帧。
    private const int k_ChargeCheckStartFrame = 88;
    // 冲撞检查命中分支的最后一个配置帧。
    private const int k_ChargeCheckEndFrame = 166;
    // 切入冲撞命中分支时的动画起播帧，也用来跳过之前的动作震动。
    private const int k_HitTargetStartFrame = 167;
    // 这一敌人提供攻击配置和空间检测的组件。
    private EnemyAttackHitbox m_hitbox;
    // 进入本次攻击时从轮转序列取出的招式配置。
    private EnemyAttackHitbox.Attack m_attack;
    // 下一条还没发给镜头的动作震动索引。
    private int m_actionShakeIndex;
    // 本次招式的命中配置，切进撞墙分支后清空。
    private EnemyAttackHitbox.HitWindow[] m_hits;
    // 下次出招的序列索引跨状态保留，其余命中和探测游标在每次进状态时重置。
    private int m_nextAttack;
    // 当前还没处理完的命中索引，命中或确认过期时往后走。
    private int m_hitIndex;
    // 本次挥击窗口是否已有一帧样本。有时才用上次位置做扫掠。
    private bool m_sampledWindow;
    // 同一命中窗口上次的第一个攻击点位置。
    private Vector3 m_previousCenter;
    // 同一命中窗口上次的第二个攻击点位置。
    private Vector3 m_previousSecondCenter;
    // Animator 是否成功接收本次攻击或分支的播放请求。
    private bool m_playing;
    // 攻击起手仍可朝目标靠近的动画秒数截止点。
    private float m_aimUntil;
    // 本招冲撞已经进入撞墙或击中分支，阻止重复切入。
    private bool m_chargeBranched;
    // 控制器记录的待处理撞墙信号，下次接触检查会尝试切分支。
    private bool m_chargeHitWall;
    // 撞墙分支播完后是否还要播一段单独的收尾。
    private bool m_waitingForWallEnd;
    // 当前是否已进入冲撞命中分支，影响瞄准、探测和携带玩家。
    private bool m_hitTargetBranch;
    // 本招此前是否有轻击实际扣血，用来判断后续轻击是否改用另配的停顿。
    private bool m_hasLandedLightHit;
    // 入招时记住的玩家目标，只有仍指向同一个目标才继续瞄准。
    private Player m_aimTarget;
    // 还没到开始时间的下一条极限闪避探测索引。
    private int m_detectionIndex;

    // 本帧正在检测的伤害配置，供编辑器 Gizmos 显示。
    internal EnemyAttackHitbox.HitWindow activeHit { get; private set; }
    // 下一条等待检查的伤害配置，编辑器也能在未开始时预览。
    internal EnemyAttackHitbox.HitWindow nextHit => m_hits != null && m_hitIndex < m_hits.Length
        ? m_hits[m_hitIndex] : null;
    // 当前需要显示的闪避探测窗口，实际覆盖玩家的窗口优先。
    internal EnemyAttackHitbox.DetectionWindow activeDetection { get; private set; }
    // 当前有探测窗口覆盖玩家的实际位置，用于显示探测结果。
    internal bool detectedTarget { get; private set; }
    // 已被这一招冲撞携带的玩家。切状态、击飞或禁用时解除。
    internal Player chargeTarget { get; private set; }
    // 配置了冲撞命中分支且仍未切出原始冲撞动画阶段。
    internal bool isCharging => !m_chargeBranched && !string.IsNullOrEmpty(m_attack?.hitTargetState);

    // 配置专用闪避探测的招式由探测窗口确认极限闪避，其余招式可在伤害检测时确认。
    private bool UsesDodgeProbes => m_attack?.detections?.Length > 0;

    protected override void OnEnter(Enemy enemy)
    {
        m_hitbox = enemy.GetComponent<EnemyAttackHitbox>();
        m_attack = m_hitbox?.GetAttack(ref m_nextAttack);
        m_actionShakeIndex = 0;
        m_hits = m_attack?.hits;
        m_hitIndex = 0;
        m_detectionIndex = 0;
        m_aimTarget = enemy.target;
        activeDetection = null;
        detectedTarget = false;
        m_chargeBranched = false;
        m_chargeHitWall = false;
        m_waitingForWallEnd = false;
        m_hitTargetBranch = false;
        m_hasLandedLightHit = false;
        m_sampledWindow = false;
        // 默认在首个命中点前停止靠近，招式配置和冲撞可以覆盖这个时间。
        m_aimUntil = m_hits != null && m_hits.Length > 0 ? Mathf.Max(0f, GetHitTime(m_hits[0]) - 0.22f) : 0f;
        if (m_attack != null && m_attack.aimUntilFrame > 0)
        {
            m_aimUntil = m_attack.aimUntilFrame / k_FramesPerSecond;
        }
        if (isCharging)
        {
            m_aimUntil = 60f / k_FramesPerSecond;
        }
        m_playing = enemy.animator.PlayAttack(m_attack?.stateName ?? "Attack01");
    }

    protected override void OnStep(Enemy enemy)
    {
        if (m_playing && !enemy.animator.IsAttackFinished())
        {
            if (!enemy.animator.TryGetAttackTime(out float time))
            {
                return;
            }

            // 跟随目标有截止时间。转向倍率可以另外由配置窗口控制。
            bool canApproach = time < m_aimUntil && (!m_chargeBranched || m_hitTargetBranch);
            float turnScale = GetAimSpeed(time, canApproach);
            if ((canApproach || turnScale > 0f) && enemy.target == m_aimTarget)
            {
                if (enemy.TryGetChaseDirection(out Vector3 direction))
                {
                    if (turnScale > 0f)
                    {
                        enemy.TurnToward(direction, turnScale);
                    }
                    if (canApproach && m_attack?.aimInPlace != true)
                    {
                        enemy.CloseAttackGap(direction);
                    }
                }
                else if (canApproach && m_attack?.aimInPlace == true)
                {
                    FinishAttack(enemy);
                    return;
                }
            }

            if (m_attack == null || m_attack.finishFrame == 0 ||
                time < m_attack.finishFrame / k_FramesPerSecond)
            {
                return;
            }
        }

        FinishAttack(enemy);
    }

    protected override void OnExit(Enemy enemy)
    {
        ReleaseChargeTarget(enemy);
        activeHit = null;
        activeDetection = null;
        detectedTarget = false;
    }

    // 同一时刻多个转向窗口重叠时，使用当前最大的倍率。
    private float GetAimSpeed(float time, bool canApproach)
    {
        if (m_chargeBranched && !m_hitTargetBranch)
        {
            return 0f;
        }
        var windows = m_attack?.aimWindows;
        if (windows == null || windows.Length == 0)
        {
            return canApproach ? 1f : 0f;
        }

        float frame = time * k_FramesPerSecond;
        float speed = 0f;
        foreach (var window in windows)
        {
            speed = Mathf.Max(speed, window.GetSpeed(frame));
        }
        return speed;
    }

    private void FinishAttack(Enemy enemy)
    {
        // 冲撞撞墙后如果有后续收招动画，先播完它，再回待机或追击。
        if (m_waitingForWallEnd)
        {
            m_waitingForWallEnd = false;
            m_playing = enemy.animator.PlayAttack(m_attack.hitWallEndState, 0f, 0.08f);
        }
        else if (enemy.TryGetChaseDirection(out Vector3 separation) && !enemy.IsInAttackRange(separation))
        {
            enemy.states.Change<ChaseEnemyState>();
        }
        else
        {
            enemy.states.Change<IdleEnemyState>();
        }
    }

    internal void CheckContact(Enemy enemy)
    {
        activeHit = null;
        var target = enemy.target;
        if (!enemy.animator.TryGetAttackTime(out float time, out float progress))
        {
            return;
        }

        // 先按当前动画时间更新极限闪避探测，再看冲撞是否切分支，最后推进震动和伤害。
        UpdateDetection(enemy, target, time);

        if (TryBranchCharge(enemy, target, time, progress) || target == null)
        {
            return;
        }

        var actionShakes = m_attack?.actionShakes;
        while (actionShakes != null && m_actionShakeIndex < actionShakes.Length &&
               time >= actionShakes[m_actionShakeIndex].frame / k_FramesPerSecond)
        {
            target.RequestCameraShake(actionShakes[m_actionShakeIndex++].settings);
        }

        if (m_hits == null || !target.isAlive || enemy.health.currentHealth == 0)
        {
            return;
        }

        while (m_hitIndex < m_hits.Length)
        {
            var hit = m_hits[m_hitIndex];
            if (time < GetHitTime(hit))
            {
                return;
            }

            // 单点判定到时就把索引前移，无论击中还是挥空，这一个点都只检查一次。
            if (hit.attackFrame > 0)
            {
                m_hitIndex++;
                activeHit = hit;
                bool contacted = m_hitbox.CheckCylinderContact(target, hit);
                if (contacted)
                {
                    ApplyHit(enemy, target, hit);
                }
                // 没有专用探测的招式，还会测试玩家闪避开始的位置是否本来会被打到。
                else if (!UsesDodgeProbes && target.states.current is DodgePlayerState dodge &&
                         dodge.TryGetDodgeOrigin(out Bounds origin) && m_hitbox.CheckCylinderContact(origin, hit))
                {
                    dodge.ConfirmPerfectDodge(target, enemy);
                }
                if (hit.launch)
                {
                    ReleaseChargeTarget(enemy);
                }
                if (contacted && (!target.isAlive || enemy.isInHitStop))
                {
                    return;
                }
                continue;
            }

            // 挥击窗口没结束时继续采样挥击路径，命中或窗口用尽后才推进下一击。
            if (time < hit.start + hit.duration)
            {
                CheckSwing(enemy, target, hit);
                return;
            }
            m_hitIndex++;
            m_sampledWindow = false;
        }
    }

    private static float GetHitTime(EnemyAttackHitbox.HitWindow hit) =>
        hit.attackFrame > 0 ? hit.attackFrame / k_FramesPerSecond : hit.start;

    // 用上一帧和这一帧的攻击点做扫掠。窗口第一帧只用当前位置，有第二挂点则也参与。
    private void CheckSwing(Enemy enemy, Player target, EnemyAttackHitbox.HitWindow hit)
    {
        activeHit = hit;
        Vector3 center = m_hitbox.GetCenter(hit, hit.point);
        Vector3 secondCenter = m_hitbox.GetCenter(hit, hit.secondPoint);
        bool contact = m_hitbox.CheckContact(target, m_sampledWindow ? m_previousCenter : center, center, hit.radius) ||
            (hit.secondPoint != null && m_hitbox.CheckContact(target,
                m_sampledWindow ? m_previousSecondCenter : secondCenter, secondCenter, hit.radius));

        if (!contact && !UsesDodgeProbes &&
            target.states.current is DodgePlayerState dodge && dodge.TryGetDodgeOrigin(out Bounds origin) &&
            (EnemyAttackHitbox.CheckDodgeOrigin(origin, m_sampledWindow ? m_previousCenter : center, center, hit.radius) ||
             (hit.secondPoint != null && EnemyAttackHitbox.CheckDodgeOrigin(origin,
                 m_sampledWindow ? m_previousSecondCenter : secondCenter, secondCenter, hit.radius))))
        {
            dodge.ConfirmPerfectDodge(target, enemy);
        }

        m_previousCenter = center;
        m_previousSecondCenter = secondCenter;
        // 保存这次采样位置给下一帧。成功接触后清除采样标记，下一击从自己的起点开始。
        m_sampledWindow = true;

        if (contact)
        {
            m_hitIndex++;
            m_sampledWindow = false;
            ApplyHit(enemy, target, hit);
        }
    }

    private void ApplyHit(Enemy enemy, Player target, EnemyAttackHitbox.HitWindow hit)
    {
        // 前面已成功结算过轻击时，可以改用本击配置的后续停顿长度。
        bool lightHit = hit.reaction == PlayerHitReaction.Light;
        int stopFrames = lightHit && m_hasLandedLightHit && hit.followUpHitStopFrames > 0
            ? hit.followUpHitStopFrames
            : hit.hitStopFrames;
        if (target.TryApplyDamage(hit.damage, enemy, hit.reaction, stopFrames / k_FramesPerSecond,
                allowHitBasedDodge: !UsesDodgeProbes))
        {
            enemy.animator.PlayAttackImpact(hit.impactAudio);
            m_hasLandedLightHit |= lightHit;

            var actionShakes = m_attack?.actionShakes;
            if (hit.attackFrame == 0 && actionShakes != null && m_actionShakeIndex < actionShakes.Length &&
                actionShakes[m_actionShakeIndex].frame / k_FramesPerSecond < hit.start + hit.duration)
            {
                target.RequestCameraShake(actionShakes[m_actionShakeIndex++].settings);
            }

            // 冲撞进入命中分支后，可以暂时携带仍存活的玩家，击飞命中点会释放它。
            if (m_hitTargetBranch && !hit.launch && target.isAlive && chargeTarget == null)
            {
                chargeTarget = target;
                target.BeginChargeCarry(enemy);
            }
            target.RequestCameraShake(hit.hitShake);
        }
    }

    // 供玩家闪避状态查询，剩余无敌时间内是否还有可能覆盖闪避起点的探测窗口。
    internal bool HasPendingDodgeProbe(Enemy enemy, Bounds origin, float remainingDodgeTime)
    {
        if (!UsesDodgeProbes || m_hits == null || m_chargeHitWall || enemy.health.currentHealth <= 0 ||
            !enemy.animator.TryGetAttackTime(out float time))
        {
            return false;
        }

        // 在当前动画时刻上加剩余无敌时长，得到这次查询愿意等待的最晚探测起点。
        float lastProbeStart = time + remainingDodgeTime;
        foreach (var probe in m_attack.detections)
        {
            float start = probe.frame / k_FramesPerSecond;
            if (start > lastProbeStart)
            {
                break;
            }
            if (time < start + probe.duration && CanCheckDodgeProbe(probe) &&
                CheckDodgeProbe(enemy, probe, origin))
            {
                return true;
            }
        }
        return false;
    }

    private bool CanCheckDodgeProbe(EnemyAttackHitbox.DetectionWindow probe) =>
        !m_hitTargetBranch || probe.frame != 76;

    private bool CheckDodgeProbe(Enemy enemy, EnemyAttackHitbox.DetectionWindow probe, Bounds bounds) =>
        m_hitbox.CheckSectorContact(bounds, enemy.transform.TransformPoint(probe.offset),
            probe.radius, probe.height, probe.angle);

    private void UpdateDetection(Enemy enemy, Player target, float time)
    {
        activeDetection = null;
        detectedTarget = false;
        var detections = m_attack?.detections;
        if (detections == null || m_hits == null || m_chargeHitWall || enemy.health.currentHealth <= 0 ||
            target == null || !target.isAlive || !target.controller.enabled)
        {
            return;
        }

        // 索引先越过所有已经开始的探测，再从这些窗口中筛还没结束的。
        while (m_detectionIndex < detections.Length &&
               time >= detections[m_detectionIndex].frame / k_FramesPerSecond)
        {
            m_detectionIndex++;
        }
        var dodge = target.states.current as DodgePlayerState;
        Bounds origin = default;
        bool hasDummy = dodge != null && dodge.TryGetDodgeOrigin(out origin);
        // 从最近启动的窗口往回看，分别检查闪避前的包围盒和玩家现在的包围盒。
        for (int i = m_detectionIndex - 1; i >= 0; i--)
        {
            var probe = detections[i];
            if (time >= probe.frame / k_FramesPerSecond + probe.duration || !CanCheckDodgeProbe(probe))
            {
                continue;
            }

            activeDetection ??= probe;

            if (hasDummy && CheckDodgeProbe(enemy, probe, origin))
            {
                dodge.ConfirmPerfectDodge(target, enemy);
                hasDummy = false;
            }

            if (!detectedTarget && CheckDodgeProbe(enemy, probe, target.controller.bounds))
            {
                activeDetection = probe;
                detectedTarget = true;
            }
        }
    }

    // 在冲撞的指定动画阶段撞上墙时先记标记，随后由接触检查统一切动画。
    internal void NotifyWallContact(Enemy enemy)
    {
        if (!m_chargeBranched && !string.IsNullOrEmpty(m_attack?.hitWallState) &&
            enemy.animator.TryGetAttackTime(out _, out float progress) && progress > 0.2f)
        {
            m_chargeHitWall = true;
        }
    }

    private bool TryBranchCharge(Enemy enemy, Player target, float time, float progress)
    {
        if (m_chargeBranched || enemy.health.currentHealth == 0)
        {
            return false;
        }

        // 撞墙分支优先，切入后清掉本招剩余的伤害和探测。
        if (m_chargeHitWall)
        {
            m_chargeHitWall = false;
            if (enemy.animator.PlayAttack(m_attack.hitWallState, 0f, 0.08f))
            {
                m_chargeBranched = true;
                m_waitingForWallEnd = !string.IsNullOrEmpty(m_attack.hitWallEndState);
                m_actionShakeIndex = m_attack.actionShakes?.Length ?? 0;
                m_hits = null;
                activeDetection = null;
                detectedTarget = false;
                return true;
            }
        }

        // 冲撞只有在规定动画区间且目标进入检测扇形时，才跳到命中分支的指定起播点。
        if (!string.IsNullOrEmpty(m_attack?.hitTargetState) && target != null && target.isAlive &&
            progress < 0.38f && time >= k_ChargeCheckStartFrame / k_FramesPerSecond &&
            time <= k_ChargeCheckEndFrame / k_FramesPerSecond &&
            m_hitbox.CheckSectorContact(target, enemy.transform.TransformPoint(0f, 0.75f, 0f), 5f, 1.5f, 210f) &&
            enemy.animator.PlayAttack(m_attack.hitTargetState, k_HitTargetStartFrame / k_FramesPerSecond, 0.1f))
        {
            // 切分支时跳过起播点之前的震动配置，避免补播已跨过的反馈。
            var actionShakes = m_attack.actionShakes;
            while (actionShakes != null && m_actionShakeIndex < actionShakes.Length &&
                   actionShakes[m_actionShakeIndex].frame < k_HitTargetStartFrame)
            {
                m_actionShakeIndex++;
            }
            m_chargeBranched = true;
            m_hitTargetBranch = true;
            return true;
        }
        return false;
    }

    // 攻击命中击飞、退出或敌人禁用时解除携带关系。
    internal void ReleaseChargeTarget(Enemy enemy)
    {
        chargeTarget?.EndChargeCarry(enemy);
        chargeTarget = null;
    }
}
