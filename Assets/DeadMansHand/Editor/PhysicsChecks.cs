using System;
using UnityEngine;

namespace DeadMansHand
{
    public static class PhysicsChecks
    {
        static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception("Physics check failed: " + message);
        }

        static float[] SpringTrajectory(float stiffness, float damping)
        {
            var sample = new GameObject("Spring trajectory sample");
            try
            {
                var spring = sample.AddComponent<CardSpring>();
                spring.stiffness = stiffness;
                spring.damping = damping;
                spring.inertia = 1f;
                spring.Kick(30f);
                var angles = new float[120];
                for (int i = 0; i < angles.Length; i++)
                {
                    spring.Simulate(1f / 60f);
                    angles[i] = spring.Angle;
                }
                return angles;
            }
            finally { UnityEngine.Object.DestroyImmediate(sample); }
        }

        static float MaximumDifference(float[] first, float[] second)
        {
            float difference = 0f;
            for (int i = 0; i < first.Length; i++)
                difference = Mathf.Max(difference, Mathf.Abs(first[i] - second[i]));
            return difference;
        }

        public static void Run()
        {
            var oldMode = Physics2D.simulationMode;
            GameObject root = null;
            try
            {
                Physics2D.simulationMode = SimulationMode2D.Script;
                root = new GameObject("Physics verification");
                var physics = root.AddComponent<SparePhysics>();
                physics.impulsePixels = 210f;
                physics.WallsEnabled = true;
                physics.Launch(false);
                for (int i = 0; i < 180; i++) Physics2D.Simulate(1f / 60f);
                float withWalls = physics.PixelPosition.x;
                Require(withWalls < 85f, "card remains within tray with walls");

                physics.WallsEnabled = false;
                physics.Launch(false);
                for (int i = 0; i < 180; i++) Physics2D.Simulate(1f / 60f);
                float withoutWalls = physics.PixelPosition.x;
                Require(withoutWalls > 90f && withoutWalls > withWalls + 8f,
                    "removing walls changes physical travel");

                physics.impulsePixels = 180f;
                physics.Launch(false);
                Physics2D.Simulate(1f / 60f);
                float slow = physics.SpeedPixels;
                physics.impulsePixels = 240f;
                physics.Launch(false);
                Physics2D.Simulate(1f / 60f);
                Require(physics.SpeedPixels > slow * 1.25f, "impulse controls launch speed");
                physics.Launch(true);
                physics.UpdateLifetime(1.51f);
                Require(!physics.Active && physics.FellBack, "fallback ends active simulation");
                Require(Mathf.Abs(physics.PixelPosition.x - 40f) < 0.01f,
                    "fallback uses designated resting location");
                UnityEngine.Object.DestroyImmediate(root);
                root = new GameObject("Spring verification");
                var spring = root.AddComponent<CardSpring>();
                spring.Kick(60f);
                for (int i = 0; i < 200; i++) spring.Simulate(i % 5 == 0 ? 0.25f : 1f / 60f);
                Require(!float.IsNaN(spring.Angle) && !float.IsInfinity(spring.Angle)
                    && Mathf.Abs(spring.Angle) <= 8f, "spring remains finite under slow frames");
                Require(Mathf.Abs(spring.Angle) < 0.01f, "damped spring returns to rest");
                spring.reducedMotion = true;
                spring.Kick(80f);
                spring.Simulate(1f / 60f);
                Require(spring.Angle == 0f && spring.AngularVelocity == 0f,
                    "reduced motion disables angular animation");
                Require(MaximumDifference(SpringTrajectory(20f, 10f), SpringTrajectory(120f, 10f)) > 0.5f,
                    "changing stiffness changes angular trajectory by over half a degree");
                Require(MaximumDifference(SpringTrajectory(60f, 2f), SpringTrajectory(60f, 20f)) > 0.5f,
                    "changing damping changes angular trajectory by over half a degree");
                Debug.Log("PhysicsChecks PASS: wall contact, impulse, fallback, stable spring, stiffness/damping response, reduced motion.");
            }
            finally
            {
                if (root) UnityEngine.Object.DestroyImmediate(root);
                Physics2D.simulationMode = oldMode;
            }
        }
    }
}
