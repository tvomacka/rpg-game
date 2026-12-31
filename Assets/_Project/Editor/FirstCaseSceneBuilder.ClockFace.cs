using System;
using RpgGame.Interaction;
using RpgGame.Investigation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgGame.Editor
{
    /// <summary>The stopped clock's face: the marks and hands drawn on the scene's clock from the time in the case data.</summary>
    public static partial class FirstCaseSceneBuilder
    {
        /// <summary>The fact on the stopped-clock clue that the clock face shows ("9:40"); the clue texts insert the same value.</summary>
        private const string StoppedAtFact = "stopped_at";

        /// <summary>The clock's stop time, read from the clue's fact ("H:MM") so the face and the texts share one value.</summary>
        private static (int Hour, int Minute) StoppedAt(ClueDefinition clock)
        {
            string value = null;
            foreach (ClueFact f in clock.Facts)
                if (f.Key == StoppedAtFact) value = f.Value;
            string[] parts = value?.Split(':');
            if (parts == null || parts.Length != 2 || !int.TryParse(parts[0], out int h) || !int.TryParse(parts[1], out int m) ||
                h < 0 || h > 23 || m < 0 || m > 59)
                throw new InvalidOperationException($"Clue '{clock.Id}' needs a '{StoppedAtFact}' fact like \"21:40\", has \"{value}\".");
            return (h, m);
        }

        /// <summary>
        /// Hands and quarter marks on the plate the clock is made of, so the stopped time reads from the camera.
        /// The face looks toward −z; seen from the room, 12 is up (+y) and 3 is to the right (+x).
        /// </summary>
        private static void BuildClockFace(Transform clock, Bounds face, Materials mats, (int Hour, int Minute) time)
        {
            Vector3 centre = clock.InverseTransformPoint(face.center);
            centre.z = clock.InverseTransformPoint(face.min).z - 0.006f; // just in front of the plate
            float radius = face.extents.x;

            for (int h = 0; h < 12; h += 3)
                ClockPiece($"Mark_{(h == 0 ? 12 : h)}", clock, centre, h * 30f, radius * 0.78f, radius * 0.14f, 0.03f, mats.ClockHand);
            (float hourAngle, float minuteAngle) = HandAngles(time);
            ClockPiece(HourHand, clock, centre, hourAngle, radius * 0.27f, radius * 0.54f, 0.04f, mats.ClockHand);
            ClockPiece(MinuteHand, clock, centre, minuteAngle, radius * 0.37f, radius * 0.74f, 0.025f, mats.ClockHand);
        }

        public const string HourHand = "HourHand", MinuteHand = "MinuteHand";
        /// <summary>The clue whose stop time the clock face shows; the face is drawn on the object that grants it.</summary>
        public const string StoppedClockClue = "stopped_clock";
        private const string ClockModel = "Prop_WallClock";

        /// <summary>Degrees clockwise from 12 for the hour and minute hands at the clue's stop time.</summary>
        public static (float Hour, float Minute) HandAngles(ClueDefinition stoppedClock) => HandAngles(StoppedAt(stoppedClock));

        private static (float Hour, float Minute) HandAngles((int Hour, int Minute) time) =>
            ((time.Hour % 12 + time.Minute / 60f) * 30f, time.Minute * 6f);

        /// <summary>
        /// The clock face is derived from the case data, so it is generated even though the clock itself is the scene's:
        /// the marks and hands on the object that grants the stopped-clock clue are replaced, wherever it hangs.
        /// </summary>
        private static void RedrawClockFace(CaseDefinition caseDef, Materials mats)
        {
            ClueDefinition clue = caseDef.FindClue(StoppedClockClue)
                                  ?? throw new InvalidOperationException($"{CasePath} has no clue '{StoppedClockClue}'.");
            Transform clock = ClockOf(clue)
                              ?? throw new InvalidOperationException($"No object in the scene grants '{StoppedClockClue}'.");
            Transform model = clock.Find(ClockModel)
                              ?? throw new InvalidOperationException($"{clock.name} has no {ClockModel} model to draw the face on.");
            for (int i = clock.childCount - 1; i >= 0; i--)
            {
                Transform piece = clock.GetChild(i);
                if (piece.name.StartsWith("Mark_") || piece.name == HourHand || piece.name == MinuteHand)
                    Object.DestroyImmediate(piece.gameObject);
            }
            BuildClockFace(clock, PlaceholderArtBuilder.RendererBounds(model.gameObject), mats, StoppedAt(clue));
        }

        /// <summary>The object in the open scene whose definition grants <paramref name="clue"/>.</summary>
        public static Transform ClockOf(ClueDefinition clue)
        {
            foreach (Interactable it in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (it.Definition != null && it.Definition.Clues != null && Array.IndexOf(it.Definition.Clues, clue.Id) >= 0)
                    return it.transform;
            return null;
        }

        /// <summary>A thin bar on the clock face, <paramref name="angle"/> degrees clockwise from 12, centred <paramref name="distance"/> out.</summary>
        private static void ClockPiece(string name, Transform clock, Vector3 centre, float angle, float distance, float length,
                                       float width, Material mat)
        {
            float rad = angle * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f);
            GameObject bar = Box(name, clock, centre + dir * distance, new Vector3(width, length, 0.008f), mat);
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, -angle);
            Object.DestroyImmediate(bar.GetComponent<Collider>()); // the plate's collider is what gets clicked
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
