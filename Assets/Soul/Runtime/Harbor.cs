using UnityEngine;
using static Soul.Parts;

namespace Soul
{
    // An original rooftop movement course. Only the shared Course.Solids are walkable.
    static class Harbor
    {
        public static void Build(Parts p, Transform root)
        {
            foreach (var block in Course.Solids)
                p.Box(Point(block.Center), Point(block.Size), Quaternion.identity, block.Color);
            DeckLayout.Deck(p);
            DeckLayout.Markers(p);
            p.Build("Flight deck", root);
            DeckLayout.Skyline(p);
            var city = p.Build("Distant harbor", root);
            city.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
