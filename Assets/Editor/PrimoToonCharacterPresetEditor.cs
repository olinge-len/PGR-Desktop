using PGRDesktop.Characters;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Editor
{
    [CustomEditor(typeof(PrimoToonCharacterPreset))]
    [CanEditMultipleObjects]
    public sealed class PrimoToonCharacterPresetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            PrimoToonCharacterPreset preset = null;
            foreach (var selected in targets)
            {
                if (AssetDatabase.GetAssetPath(selected) == PrimoToonTrialBuilder.PresetPath)
                {
                    preset = (PrimoToonCharacterPreset)selected;
                    break;
                }
            }

            if (preset == null)
            {
                DrawDefaultInspector();
                return;
            }

            if (!AssetDatabase.IsValidFolder(PrimoToonTrialBuilder.TrialMaterialFolder))
            {
                EditorGUILayout.HelpBox("请先运行 PGR Desktop → 6. Build PrimoToon Trial 生成材质。", MessageType.Info);
                DrawDefaultInspector();
                return;
            }

            EditorGUILayout.HelpBox("进入 Play 模式，在 Game 视图中实时预览红莲。退出后可按 Ctrl+S 保存。", MessageType.Info);
            if (DrawDefaultInspector())
            {
                ApplyToGeneratedMaterials(preset);
            }
        }

        private static void ApplyToGeneratedMaterials(PrimoToonCharacterPreset preset)
        {
            var guids = AssetDatabase.FindAssets("t:Material", new[] { PrimoToonTrialBuilder.TrialMaterialFolder });
            foreach (var guid in guids)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material == null || material.shader == null || material.shader.name != PrimoToonTrialBuilder.ShaderName)
                {
                    continue;
                }

                Undo.RecordObject(material, Undo.GetCurrentGroupName());
                PrimoToonTrialBuilder.ApplyPreset(material, preset);
            }

            EditorApplication.QueuePlayerLoopUpdate();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}
