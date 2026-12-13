using System.Collections.Generic;

// 校验只报告字段路径，不排序、不回填，不改变已经调好的招式
internal static class PlayerConfigurationValidator
{
    internal static string[] GetIssues(PlayerAttackSettings settings)
    {
        var issues = new List<string>();
        var combo = settings.ConfiguredNormalCombo;
        if (combo == null || combo.Length == 0) issues.Add("normalCombo 为空，将使用默认连段");
        else
        {
            for (int i = 0; i < combo.Length; i++)
            {
                var attack = combo[i];
                string path = $"normalCombo[{i}]";
                Animation(issues, path + ".animation", attack.animation);
                Animation(issues, path + ".recoveryAnimation", attack.recoveryAnimation);
                Number(issues, path + ".chainTime", attack.chainTime);
                if (attack.hits == null || attack.hits.Length == 0)
                {
                    issues.Add(path + ".hits 不能为空");
                    continue;
                }
                int previousFrame = -1;
                for (int j = 0; j < attack.hits.Length; j++)
                {
                    var hit = attack.hits[j];
                    string hitPath = $"{path}.hits[{j}]";
                    Timing(issues, hitPath, hit.timing, ref previousFrame);
                    Number(issues, hitPath + ".actionShakeRadius", hit.actionShakeRadius);
                    Number(issues, hitPath + ".cylinderRadius", hit.cylinderRadius);
                    Number(issues, hitPath + ".cylinderForward", hit.cylinderForward, true);
                    Number(issues, hitPath + ".shakeAngle", hit.shakeAngle, true);
                }
            }
        }

        Special(issues, "normalSpecial", settings.normalSpecial);
        Special(issues, "enhancedSpecial", settings.enhancedSpecial);
        if (settings.enhancedEnergyCost <= 0) issues.Add("enhancedEnergyCost 必须大于 0");
        Number(issues, "actionShakeFrequency", settings.actionShakeFrequency);
        Number(issues, "actionShakeDuration", settings.actionShakeDuration);

        if (settings.dodgeCounter == null) issues.Add("dodgeCounter 缺失");
        else
        {
            var counter = settings.dodgeCounter;
            int previousFrame = -1;
            if (counter.hits == null || counter.hits.Length == 0) issues.Add("dodgeCounter.hits 不能为空");
            else for (int i = 0; i < counter.hits.Length; i++)
                Timing(issues, $"dodgeCounter.hits[{i}]", counter.hits[i], ref previousFrame);
            Number(issues, "dodgeCounter.damageScale", counter.damageScale);
            Number(issues, "dodgeCounter.attackCancelTime", counter.attackCancelTime);
            Number(issues, "dodgeCounter.shakeRadius", counter.shakeRadius);
            Frames(issues, "dodgeCounter.invulnerableFrames", counter.invulnerableFrames);
            Frames(issues, "dodgeCounter.dashCancelFrame", counter.dashCancelFrame);
            Frames(issues, "dodgeCounter.recoveryFrame", counter.recoveryFrame);
            Frames(issues, "dodgeCounter.shakeFrame", counter.shakeFrame);
        }

        if (settings.dodgeRush == null) issues.Add("dodgeRush 缺失");
        else
        {
            var rush = settings.dodgeRush;
            int previousFrame = -1;
            Timing(issues, "dodgeRush.hit", rush.hit, ref previousFrame);
            Number(issues, "dodgeRush.damageScale", rush.damageScale);
            Number(issues, "dodgeRush.targetRange", rush.targetRange);
            Number(issues, "dodgeRush.shakeRadius", rush.shakeRadius);
            Frames(issues, "dodgeRush.attackCancelFrame", rush.attackCancelFrame);
            Frames(issues, "dodgeRush.recoveryFrame", rush.recoveryFrame);
            Frames(issues, "dodgeRush.shakeFrame", rush.shakeFrame);
        }
        return issues.ToArray();
    }

    private static void Special(List<string> issues, string path, PlayerAttackSettings.SpecialAttack attack)
    {
        if (attack == null) { issues.Add(path + " 缺失"); return; }
        Phase(issues, path + ".start", attack.start);
        Phase(issues, path + ".attack", attack.attack);
        Phase(issues, path + ".recovery", attack.recovery);
        Frames(issues, path + ".startDodgeEndFrame", attack.startDodgeEndFrame, -1);
        Frames(issues, path + ".attackDodgeStartFrame", attack.attackDodgeStartFrame);
        Frames(issues, path + ".attackNormalCancelFrame", attack.attackNormalCancelFrame, -1);
        Frames(issues, path + ".attackSpecialCancelFrame", attack.attackSpecialCancelFrame, -1);
        Frames(issues, path + ".recoveryAttackCancelFrame", attack.recoveryAttackCancelFrame);
        Frames(issues, path + ".recoveryMoveCancelFrame", attack.recoveryMoveCancelFrame);
        Frames(issues, path + ".recoveryInvulnerableFrames", attack.recoveryInvulnerableFrames);
        Frames(issues, path + ".attackCameraFrame", attack.attackCameraFrame);
    }

    private static void Phase(List<string> issues, string path, PlayerAttackSettings.SpecialPhase phase)
    {
        Animation(issues, path + ".animation", phase.animation);
        if (phase.hits == null) return;
        int previousFrame = -1;
        for (int i = 0; i < phase.hits.Length; i++)
        {
            var hit = phase.hits[i];
            string hitPath = $"{path}.hits[{i}]";
            Timing(issues, hitPath, hit.timing, ref previousFrame);
            Number(issues, hitPath + ".damageScale", hit.damageScale);
            Number(issues, hitPath + ".fanRadius", hit.fanRadius);
            Number(issues, hitPath + ".boxDepth", hit.boxDepth);
            Number(issues, hitPath + ".shakeRadius", hit.shakeRadius);
            Number(issues, hitPath + ".shakeAngle", hit.shakeAngle, true);
        }
    }

    private static void Timing(List<string> issues, string path, PlayerAttackSettings.HitTiming timing, ref int previousFrame)
    {
        Frames(issues, path + ".frame", timing.frame);
        Frames(issues, path + ".targetStopFrames", timing.targetStopFrames);
        Frames(issues, path + ".attackerStopFrames", timing.attackerStopFrames);
        if (timing.frame < previousFrame) issues.Add(path + ".frame 必须按帧非递减排列");
        previousFrame = timing.frame;
    }

    private static void Frames(List<string> issues, string path, int value, int minimum = 0)
    {
        if (value < minimum) issues.Add(path + $" 不能小于 {minimum}");
    }

    private static void Number(List<string> issues, string path, float value, bool allowNegative = false)
    {
        if (float.IsNaN(value) || float.IsInfinity(value) || (!allowNegative && value < 0f))
            issues.Add(path + " 必须是有效的" + (allowNegative ? "有限数值" : "非负数值"));
    }

    private static void Animation(List<string> issues, string path, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) issues.Add(path + " 缺少完整动画名");
    }
}
