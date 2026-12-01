#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 把各页面的底板（Image 123 系列）整理进左右面板并铺满：
/// 位置写进场景，运行前后都能看到；缺少底板的页面从第一页复制。
/// </summary>
[InitializeOnLoad]
public static class WingInstaller
{
    const string PrefKey = "HuaweiBei.Wings.Installed.v1";
    static readonly string[] Pages = { "Canvas main1", "Canvas main2", "Canvas main3", "Canvas main4", "Canvas main5" };

    static WingInstaller()
    {
        EditorApplication.delayCall += () => Install(false);
    }

    [MenuItem("Tools/华为杯/整理页面底板")]
    static void InstallMenu()
    {
        Install(true);
    }

    static void Install(bool force)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!force && EditorPrefs.GetBool(PrefKey, false)) return;

        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "SampleScene") return;

        List<GameObject> roots = new List<GameObject>(scene.GetRootGameObjects());
        GameObject first = FindByName(roots, "Canvas main1");
        if (first == null) return;

        List<Transform> sourceWings = CollectWings(first.transform);
        if (sourceWings.Count == 0) return;
        sourceWings.Sort((a, b) => a.position.x.CompareTo(b.position.x));

        bool changed = false;

        for (int i = 0; i < Pages.Length; i++)
        {
            GameObject page = FindByName(roots, Pages[i]);
            if (page == null) continue;

            string index = page.name.Replace("Canvas main", "");
            Transform left = FindPanel(page.transform, "Canvas left" + index);
            Transform right = FindPanel(page.transform, "Canvas right" + index);
            if (left == null || right == null) continue;

            List<Transform> wings = CollectWings(page.transform);
            wings.Sort((a, b) => a.position.x.CompareTo(b.position.x));

            Transform leftWing = wings.Count > 0 ? wings[0] : null;
            Transform rightWing = wings.Count > 1 ? wings[wings.Count - 1] : null;

            if (leftWing == null)
            {
                leftWing = Object.Instantiate(sourceWings[0].gameObject, left, false).transform;
                leftWing.name = sourceWings[0].name;
                Undo.RegisterCreatedObjectUndo(leftWing.gameObject, "Create Wing");
                changed = true;
            }
            else
            {
                Undo.SetTransformParent(leftWing, left, "Move Wing");
            }

            if (rightWing == null)
            {
                rightWing = Object.Instantiate(sourceWings[sourceWings.Count - 1].gameObject, right, false).transform;
                rightWing.name = sourceWings[sourceWings.Count - 1].name;
                Undo.RegisterCreatedObjectUndo(rightWing.gameObject, "Create Wing");
                changed = true;
            }
            else
            {
                Undo.SetTransformParent(rightWing, right, "Move Wing");
            }

            Stretch(leftWing);
            Stretch(rightWing);
            leftWing.SetAsFirstSibling();
            rightWing.SetAsFirstSibling();
            leftWing.gameObject.SetActive(true);
            rightWing.gameObject.SetActive(true);
            changed = true;
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        EditorPrefs.SetBool(PrefKey, true);
        Debug.Log("[WingInstaller] 页面底板整理完成");
    }

    static void Stretch(Transform t)
    {
        RectTransform rt = t as RectTransform;
        if (rt == null) return;

        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static List<Transform> CollectWings(Transform page)
    {
        List<Transform> list = new List<Transform>();
        Transform[] all = page.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t == page) continue;
            string n = t.name.Replace(" ", "");
            if (n == "Image123" || n == "Image123(1)" || n == "Image123(2)") list.Add(t);
        }
        return list;
    }

    static Transform FindPanel(Transform page, string name)
    {
        Transform[] all = page.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == name) return all[i];
        }
        return null;
    }

    static GameObject FindByName(List<GameObject> roots, string name)
    {
        for (int i = 0; i < roots.Count; i++)
        {
            Transform[] all = roots[i].GetComponentsInChildren<Transform>(true);
            for (int k = 0; k < all.Length; k++)
            {
                if (all[k] != null && all[k].name == name) return all[k].gameObject;
            }
        }
        return null;
    }
}
#endif
