using MelonLoader;

namespace SR2MP.Components.Time;

[MelonLoader.RegisterTypeInIl2Cpp]
internal sealed class ForceTimeScale : MonoBehaviour
{
    public float TimeScale = 1f;
    public float LoadingTimeScale;

    public void Update()
    {
        // After joining, native guest menus must be free to pause their local
        // simulation. The host continues to own and advance the shared world.
        if (Main.Client.IsJoined)
            return;

        if (!Main.Server.IsRunning && !Main.Client.IsConnected)
            return;

        var loading = SystemContext.Instance.SceneLoader.IsSceneLoadInProgress;
        UnityEngine.Time.timeScale = loading ? LoadingTimeScale : TimeScale;
    }
}
