using TMPro;
using UnityEngine;

public class TextGlowPulse : MonoBehaviour
{
    [SerializeField] private TMP_Text text;
    [SerializeField] private float speed = 1.5f;
    [SerializeField] private float amount = 0.25f;

    private Material mat;
    private float basePower;

    void Start()
    {
        mat = text.fontMaterial;
        basePower = mat.GetFloat("_GlowPower");
    }

    void Update()
    {
        mat.SetFloat("_GlowPower", basePower + Mathf.Sin(Time.time * speed) * amount);
    }
}