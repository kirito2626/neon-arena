using UnityEngine;

/// <summary>
/// Создаёт GameManager и HUD при старте сцены. Достаточно добавить этот компонент на пустой объект сцены.
/// </summary>
public class GameBootstrap : MonoBehaviour
{
    public static GameBootstrap Instance { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (GameManager.I == null)
        {
            gameObject.AddComponent<GameManager>();
        }
        if (GetComponent<Hud>() == null)
        {
            gameObject.AddComponent<Hud>();
        }
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-autotest")
            {
                gameObject.AddComponent<AutoTest>();
                break;
            }
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
