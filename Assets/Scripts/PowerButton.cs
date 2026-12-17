using UnityEngine;

public class PowerButton : MonoBehaviour
{
    public void ExitGame()
    {
        Debug.Log(">>> ExitGame() was called <<<"); // proves the button is wired up

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}