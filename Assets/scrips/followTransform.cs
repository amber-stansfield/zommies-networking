using UnityEngine;

public class followTransform : MonoBehaviour
{
    [SerializeField] Transform target;
    // Start is called once before the first execution of Update after the MonoBehaviour is created


    private void Update()
    {
        this.transform.position = target.position;        
    }
}
