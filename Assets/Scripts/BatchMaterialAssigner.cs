using UnityEngine;
using UnityEditor;

public class BatchMaterialAssigner : EditorWindow
{
    public Material targetMaterial;

    [MenuItem("Tools/批量上材质工具")]
    public static void ShowWindow()
    {
        GetWindow<BatchMaterialAssigner>("批量上材质");
    }

    void OnGUI()
    {
        GUILayout.Label("1. 拖入你要赋的材质球：", EditorStyles.boldLabel);
        targetMaterial = (Material)EditorGUILayout.ObjectField(targetMaterial, typeof(Material), false);

        GUILayout.Space(10);
        GUILayout.Label("2. 在 Hierarchy 中选中父物体（如'夹爪'）", EditorStyles.boldLabel);

        if (GUILayout.Button("一键给所有子物体上材质", GUILayout.Height(40)))
        {
            if (targetMaterial == null)
            {
                EditorUtility.DisplayDialog("错误", "请先指定一个材质球！", "确定");
                return;
            }

            GameObject[] selectedObjects = Selection.gameObjects;
            if (selectedObjects.Length == 0)
            {
                EditorUtility.DisplayDialog("错误", "请在 Hierarchy 中至少选中一个物体！", "确定");
                return;
            }

            int count = 0;
            foreach (GameObject obj in selectedObjects)
            {
                // 获取所有子物体中的 MeshRenderer（包括隐藏的）
                MeshRenderer[] renderers = obj.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer renderer in renderers)
                {
                    Undo.RecordObject(renderer, "Batch Assign Material");
                    renderer.sharedMaterial = targetMaterial; // 使用 sharedMaterial 避免产生材质实例
                    count++;
                }
            }
            Debug.Log($"批量替换完成！共修改了 {count} 个渲染器。");
        }
    }
}