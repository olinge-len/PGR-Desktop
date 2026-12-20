using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PGRDesktop.Characters;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public sealed class ShimmerBoneMotionTests
    {
        private const string Root = "Assets/Content/Private/Characters/";
        private const float Frame = 1f / 60f;
        private const BindingFlags Lifecycle = BindingFlags.Instance | BindingFlags.NonPublic;

        [TestCase("Selena/Xiguang/Xiguang.prefab", "ChestBone", "003", true, 5f, 7f)]
        [TestCase("Selena/Yaoxian/Yaoxian.prefab", "ChestBone", "00", false, 2.5f, 4f)]
        [TestCase("Selena/R5SailinnaMd010031.prefab", "ChestBone", "00", false, 2.5f, 4f)]
        [TestCase("PyroathDawn/R6LuxiyaMd019371.prefab", "OppeinBone", "00", false, 2.7f, 3.2f)]
        public void ChestSpringsFollowMotionThenSettle(string path, string prefix, string suffix,
            bool virtualTip, float minimumResponse, float maximumResponse)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + path);
            if (prefab == null)
                Assert.Ignore("Requires locally staged character assets.");
            var instance = Object.Instantiate(prefab);
            try
            {
                foreach (var side in new[] { "L", "R" })
                {
                    var name = prefix + side + suffix;
                    var match = instance.GetComponentsInChildren<ShimmerBoneMotion>(true)
                        .Select(item => (motion: item, config: new SerializedObject(item)))
                        .Single(item => item.config.FindProperty("chain").objectReferenceValue is Transform target &&
                                        target.name == name);
                    var (motion, config) = match;
                    Assert.That(motion.enabled, Is.True, name);
                    var bone = (Transform)config.FindProperty("chain").objectReferenceValue;
                    Assert.That(bone.childCount, Is.EqualTo(virtualTip ? 0 : 1), name);
                    Assert.That(config.FindProperty("endOffset").vector3Value.z, Is.EqualTo(virtualTip ? 0.07f : 0f).Within(0.0001f), name);
                    Invoke(motion, "Awake");
                    var rest = bone.localRotation;
                    motion.Step(Frame);
                    Assert.That(Quaternion.Angle(rest, bone.localRotation), Is.LessThan(0.1f), name);
                    var axis = virtualTip ? bone.TransformVector(Vector3.forward * 0.07f) : bone.GetChild(0).position - bone.position;
                    var direction = Vector3.Cross(axis.normalized, Vector3.up);
                    if (direction.sqrMagnitude < 0.01f)
                        direction = Vector3.Cross(axis.normalized, Vector3.right);
                    instance.transform.position += direction.normalized * Mathf.Min(axis.magnitude * 0.5f, 0.10f);
                    motion.Step(Frame);
                    var peak = Quaternion.Angle(rest, bone.localRotation);
                    Assert.That(peak, Is.InRange(minimumResponse, maximumResponse), name);
                    TestContext.WriteLine(name + ": " + peak.ToString("F2") + " degrees after step");
                    for (var frame = 0; frame < 60; frame++)
                    {
                        Invoke(motion, "Update");
                        motion.Step(Frame);
                    }
                    Assert.That(Quaternion.Angle(rest, bone.localRotation), Is.LessThan(0.15f), name);
                    Invoke(motion, "Update");
                    instance.transform.position += direction.normalized * Mathf.Min(axis.magnitude * 0.5f, 0.10f);
                    motion.Step(Frame);
                    Invoke(motion, "OnDisable");
                    Assert.That(Quaternion.Angle(rest, bone.localRotation), Is.LessThan(0.1f), name);
                    instance.transform.position += Vector3.up;
                    motion.Step(Frame);
                    Assert.That(Quaternion.Angle(rest, bone.localRotation), Is.LessThan(0.1f), name);
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [TestCase(1f / 60f, "BangsBone02")]
        [TestCase(1f / 60f, "HairBone04")]
        [TestCase(1f / 60f, "SkirtBone02")]
        [TestCase(1f / 30f, "BangsBone02")]
        [TestCase(1f / 30f, "HairBone04")]
        [TestCase(1f / 30f, "SkirtBone02")]
        public void AlphaHairAndClothSpringsRespondThenSettle(float frame, string chainName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "AlphaNimian/R7LuxiyaMd010031.prefab");
            if (prefab == null)
                Assert.Ignore("Requires locally staged Alpha Nimian assets.");
            var instance = Object.Instantiate(prefab);
            try
            {
                var matches = instance.GetComponentsInChildren<ShimmerBoneMotion>(true)
                    .Select(item =>
                    {
                        var config = new SerializedObject(item);
                        return (motion: item, config,
                            chain: config.FindProperty("chain").objectReferenceValue as Transform);
                    }).ToArray();
                Assert.That(matches.Sum(item => item.config.FindProperty("colliders").arraySize),
                    Is.GreaterThan(0), "Alpha keeps the source collision volumes on its hair/cloth springs.");
                var match = matches.Single(item => item.chain != null && item.chain.name == chainName);
                Assert.That(match.motion.enabled, Is.True, chainName);
                Assert.That(match.chain.childCount, Is.GreaterThan(0), chainName + " needs a real tip bone.");
                Invoke(match.motion, "Awake");
                var rest = match.chain.localRotation;
                match.motion.Step(frame);
                Assert.That(Quaternion.Angle(rest, match.chain.localRotation), Is.LessThan(0.1f),
                    chainName + " must be neutral at rest");
                var axis = match.chain.GetChild(0).position - match.chain.position;
                var direction = Vector3.Cross(axis.normalized, Vector3.up);
                if (direction.sqrMagnitude < 0.01f)
                    direction = Vector3.Cross(axis.normalized, Vector3.right);
                instance.transform.position += direction.normalized * Mathf.Min(axis.magnitude * 0.5f, 0.08f);
                match.motion.Step(frame);
                var peak = Quaternion.Angle(rest, match.chain.localRotation);
                Assert.That(peak, Is.GreaterThan(0.1f), chainName + " should follow the body motion");
                Assert.That(peak, Is.LessThan(60f), chainName + " should stay within a plausible angle");
                for (var index = 0; index < Mathf.CeilToInt(3f / frame); index++)
                {
                    Invoke(match.motion, "Update");
                    match.motion.Step(frame);
                }
                Assert.That(Quaternion.Angle(rest, match.chain.localRotation), Is.LessThan(1f),
                    chainName + " should settle within three seconds at " + (1f / frame).ToString("F0") + " FPS");
                Invoke(match.motion, "OnDisable");
                Assert.That(Quaternion.Angle(rest, match.chain.localRotation), Is.LessThan(0.1f),
                    chainName + " must restore its animated pose when physics is disabled");
                instance.transform.position += direction.normalized;
                match.motion.Step(frame);
                Assert.That(Quaternion.Angle(rest, match.chain.localRotation), Is.LessThan(0.1f),
                    chainName + " must stay disabled until re-enabled");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static void Invoke(ShimmerBoneMotion motion, string method) =>
            typeof(ShimmerBoneMotion).GetMethod(method, Lifecycle).Invoke(motion, null);
    }
}
