using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class circle : MonoBehaviour
{
    // Start is called before the first frame update

    private int turnon = 1; // 旋转开关，默认为0
    public float speed = 200f; // 旋转速度

    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        // 根据turnon的值来旋转或停止旋转图片
        if (turnon == 1)
        {
            // 在世界空间中绕X轴旋转
            transform.Rotate(Vector3.forward * 200 * Time.deltaTime, Space.World);
        }
    }
}