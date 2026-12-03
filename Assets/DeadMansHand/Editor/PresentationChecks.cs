using System;
using UnityEngine;

namespace DeadMansHand.Full
{
    public static class PresentationChecks
    {
        static int checks;
        static void Check(bool condition, string message)
        {
            checks++;
            if (!condition)
                throw new InvalidOperationException("Presentation check: " + message);
        }

        public static void Run()
        {
            checks = 0;
            foreach (string key in new[]{"king", "citizen", "slave", "back", "coin", "room", "prisoner", "chair"})
            {
                var sprite = ProceduralArt.SpriteFor(key);
                Check(sprite != null && sprite.texture != null, "sprite exists: " + key);
                Check(sprite.texture.filterMode == FilterMode.Point, "pixel art remains crisp: " + key);
                Check(ReferenceEquals(sprite, ProceduralArt.SpriteFor(key)), "sprite cached: " + key);
            }

            Check(ProceduralArt.SpriteFor("king") != ProceduralArt.SpriteFor("citizen") && ProceduralArt.SpriteFor("slave") != ProceduralArt.SpriteFor("citizen"), "card faces are distinct");
            Check(ProceduralArt.SpriteFor("king").rect == new Rect(34,122,470,778), "original King atlas region preserved");
            Check(ProceduralArt.SpriteFor("citizen").rect == new Rect(532,122,474,778), "original Citizen atlas region preserved");
            Check(ProceduralArt.SpriteFor("slave").rect == new Rect(1032,122,472,778), "original Slave atlas region preserved");
            var owner = new GameObject("Card spring verification", typeof(RectTransform));
            try
            {
                var spring = owner.AddComponent<DeadMansHand.CardSpring>();
                spring.Kick(120);
                spring.Simulate(.1f);
                Check(spring.Angle > 0 && spring.Angle <= DeadMansHand.CardSpring.MaximumAngle, "spring reacts within angle bound");
                for (int i = 0; i < 180; i++)
                    spring.Simulate(10);
                Check(!float.IsNaN(spring.Angle) && Mathf.Abs(spring.Angle) <= DeadMansHand.CardSpring.MaximumAngle, "stalled frames remain bounded");
                spring.Kick(100);
                spring.reducedMotion = true;
                spring.Simulate(.1f);
                Check(Mathf.Approximately(spring.Angle, 0) && Mathf.Approximately(spring.AngularVelocity, 0), "reduced motion stops spring");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }

            Debug.Log("DEAD MANS HAND PRESENTATION EDITOR CHECKS PASSED: " + checks + " assertions. Isolated coin physics is verified separately by CoinScale.VerifyPhysics in the player smoke test.");
        }
    }
}
