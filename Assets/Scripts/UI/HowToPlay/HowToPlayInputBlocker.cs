using UnityEngine;
using UnityEngine.UI;

/// <summary>Ensures how-to-play backgrounds block rays to UI below the popup.</summary>
public static class HowToPlayInputBlocker
{
    static readonly string[] BlockerGraphicNames = { "Background_frame", "Background_magiccircle" };

    public static void Apply(GameObject root)
    {
        if (root == null) return;

        var graphics = root.GetComponentsInChildren<Graphic>(true);
        for (var i = 0; i < graphics.Length; i++)
        {
            var graphic = graphics[i];
            for (var j = 0; j < BlockerGraphicNames.Length; j++)
            {
                if (graphic.gameObject.name != BlockerGraphicNames[j])
                    continue;

                graphic.raycastTarget = true;
                break;
            }
        }
    }
}