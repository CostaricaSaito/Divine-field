using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>Applies slow Z rotation to <c>Background_magiccircle</c> under a how-to-play root.</summary>
public static class HowToPlayMagicCircleSpin
{
    public const float DefaultSecondsPerRevolution = 30f;
    const string MagicCircleName = "Background_magiccircle";

    public static void Apply(GameObject root, float secondsPerRevolution = DefaultSecondsPerRevolution)
    {
        if (root == null) return;

        var transforms = root.GetComponentsInChildren<Transform>(true);
        for (var i = 0; i < transforms.Length; i++)
        {
            if (transforms[i].name != MagicCircleName)
                continue;

            var spin = transforms[i].GetComponent<RectTransformSlowRotator>();
            if (spin == null)
                spin = transforms[i].gameObject.AddComponent<RectTransformSlowRotator>();
            spin.Configure(secondsPerRevolution);
        }
    }
}

/// <summary>Continuous local Z rotation for UI decor.</summary>
public sealed class RectTransformSlowRotator : MonoBehaviour
{
    float _secondsPerRevolution = HowToPlayMagicCircleSpin.DefaultSecondsPerRevolution;
    CancellationTokenSource _cts;

    public void Configure(float secondsPerRevolution)
    {
        _secondsPerRevolution = Mathf.Max(0.01f, secondsPerRevolution);
        if (isActiveAndEnabled)
            RestartSpin();
    }

    void OnEnable() => RestartSpin();

    void OnDisable()
    {
        _cts?.Cancel();
        _cts = null;
    }

    void RestartSpin()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        _ = SpinAsync(_cts.Token);
    }

    async Task SpinAsync(CancellationToken ct)
    {
        float degreesPerSecond = -360f / _secondsPerRevolution;

        while (!ct.IsCancellationRequested)
        {
            ct.ThrowIfCancellationRequested();
            transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime);
            await Task.Yield();
        }
    }
}