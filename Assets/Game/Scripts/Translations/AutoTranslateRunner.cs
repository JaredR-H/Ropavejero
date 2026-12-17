using UnityEngine;

public class AutoTranslateRunner : MonoBehaviour
{
    void LateUpdate() => AutoTranslate.FlushPending();
}