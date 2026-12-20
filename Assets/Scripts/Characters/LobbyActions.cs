using System;
using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Characters
{
    public static class LobbyActions
    {
        public const string PyroathCharacterId = "pyroath";
        public const string LivJimengCharacterId = "liv-jimeng";
        public const string PyroathRadianceSkinId = "radiance";
        public const string PyroathDawnSkinId = "dawn-oath";
        public const string DawnBoardAction = "BoardAct0204";
        public const string DawnWeddingSceneId = "dawn-wedding";
        public const string DawnWeddingBoardAction = "BoardAct0205";
        public const string IdleState = "Idle";
        internal const string Board1 = "BoardAct0201";
        internal const string Board2 = "BoardAct0202";
        internal const string Board3 = "BoardAct0203";
        internal const string TrustIncrease = "BoardAct1001";
        internal const string RapidClick = "BoardAct1002";
        internal const string Shake = "BoardAct1003";
        internal const string Enter = "BoardAct1004";
        internal const string ExternalActivity = "BoardAct1005";
        internal const string Unattended = "BoardAct1006";
        internal const string AfterAppClose = "BoardAct1007";

        public static IReadOnlyList<(string State, string Label)> All { get; } = Array.AsReadOnly(new[]
        {
            (Board1, "看板动作1"),
            (Board2, "看板动作2"),
            (Board3, "看板动作3"),
            (TrustIncrease, "信赖提升"),
            (RapidClick, "快速点击"),
            (Enter, "链接接入"),
            (ExternalActivity, "链接时间过长"),
            (AfterAppClose, "空闲"),
            (Shake, "摇晃"),
            (Unattended, "长时未接入")
        });

        public static int StateHash(string state) => Animator.StringToHash("Base Layer." + state);

        internal static bool Supports(Animator animator)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null ||
                !animator.HasState(0, StateHash(IdleState)))
            {
                return false;
            }

            foreach (var action in All)
            {
                if (animator.HasState(0, StateHash(action.State)))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
