using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class HonglianIdleImportTests
    {
        [Test]
        public void IdleLoop_KeepsTheAuthoredEyelidCurve()
        {
            const string folder = "Assets/Content/Private/Characters/Honglian/";
            var loop = AssetDatabase.LoadAssetAtPath<AnimationClip>(folder + "Idle_Loop.anim");
            if (loop == null)
            {
                Assert.Ignore("The private Honglian idle loop is not imported in this checkout.");
            }

            var source = AssetDatabase.LoadAllAssetsAtPath(folder + "R1LuxiyaMd010011.fbx")
                .OfType<AnimationClip>().Single(clip => clip.name == "StandAct0101");
            var binding = EditorCurveBinding.FloatCurve("R1Luxiya01001Face", typeof(SkinnedMeshRenderer), "blendShape.eye01");
            var expected = AnimationUtility.GetEditorCurve(source, binding);
            var generated = AnimationUtility.GetEditorCurve(loop, binding);

            CollectionAssert.AreEqual(expected?.keys, generated?.keys,
                "The generated loop must apply the eyelid motion exported with the idle clip.");
        }
    }
}
