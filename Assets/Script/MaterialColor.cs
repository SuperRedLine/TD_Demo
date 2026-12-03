using UnityEngine;

public class MaterialColor : MonoBehaviour
{
    public Color _mColor = Color.red;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        gameObject.GetComponent<MeshRenderer>().material.color = _mColor;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
