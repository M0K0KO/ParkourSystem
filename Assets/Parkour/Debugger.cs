using UnityEngine;

public class Debugger : MonoBehaviour
{
    [SerializeField, Range(0, 1)] private float gameSpeed;
    private void OnValidate()
    {
        Time.timeScale = gameSpeed;
    }
}
