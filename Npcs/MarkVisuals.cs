using UnityEngine;

namespace PeonsPeasants.Npcs
{
    // WHAT A MARK LOOKS LIKE: the rune mark (MarkLook), the owner's approved final look (2026-12-13: the final-look page, its two redo pages,
    // art/marks/PICKS.md). NpcMarks decides who shows which mark and where it lies, and asks here for the object to show and its look per kind.
    //
    // THE PERSON IS MARKED, NOT THE AIR (the owner, 2026-12-13): a ring of runes on the ground at the person's feet over a dark band and a pool
    // of light, two ribbons of runes twirling round them (the player's own "Rune Twirl" switches them off), motes of light rising off the ring,
    // and a light in the mark's colour from the ring below, on the side of the person this player sees.
    //
    // Until the approval the look was a magenta placeholder and the rune mark sat behind a setting, "Rune Mark Preview"; both were deleted at
    // the owner's pick (2026-12-13). A config file that still holds that setting is harmless: BepInEx keeps an unknown key and nothing reads it.
    internal static class MarkVisuals
    {
        /// <summary>False when this machine cannot draw one (no graphics device, or no glowing shader): nothing is made, said once in the log.</summary>
        internal static bool Ready() => MarkLook.Ready();

        /// <summary>One mark's object, inactive, under the pool. Its kind is set by Apply.</summary>
        internal static void Make(Transform pool, NpcMarks.Mark mark, float startAngle)
        {
            var go = new GameObject("PeonsPeasants_Mark");
            go.SetActive(false);
            go.transform.SetParent(pool, false);
            mark.Object = go;
            mark.Transform = go.transform;
            MarkLook.Build(mark, startAngle);
        }

        internal static MeshRenderer Plain(MeshRenderer renderer)
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return renderer;
        }

        /// <summary>The look of a kind (1 to 3): shared materials, so a change of kind allocates nothing.</summary>
        internal static void Apply(NpcMarks.Mark mark, int kind) => MarkLook.Apply(mark, kind);
    }
}
