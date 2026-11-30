// Inspector and Scene view handles for shaping a chunk's ground without touching any code
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hedgewitch.Moors.EditorTools
{
    [CustomEditor(typeof(MoorGround))]
    public class MoorGroundEditor : Editor
    {
        private static readonly Color HillColour = new Color(0.45f, 0.9f, 0.35f);
        private static readonly Color HollowColour = new Color(0.4f, 0.65f, 1f);
        private static readonly Color StreamColour = new Color(0.3f, 0.85f, 0.95f);
        private static readonly Color WaterColour = new Color(0.25f, 0.5f, 1f);
        private static readonly Color PeatColour = new Color(0.75f, 0.5f, 0.3f);
        private static readonly Color TrackColour = new Color(0.95f, 0.8f, 0.45f);
        private static readonly Color EdgeFill = new Color(1f, 0.3f, 0.2f, 0.1f);
        private static readonly Color EdgeLine = new Color(1f, 0.3f, 0.2f, 0.7f);

        private bool pendingSave;
        private bool showMaterials;
        private GUIStyle labelStyle;

        private MoorGround Ground => (MoorGround)target;

        private string Key => MoorGroundBuilder.KeyFor(Ground);

        // Shaping needs prefab mode because the handles live in the Scene view
        private bool CanEdit => PrefabStageUtility.GetPrefabStage(Ground.gameObject) != null && Key != null;

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            SaveIfPending();
        }

        private void OnUndoRedo()
        {
            if (target != null && CanEdit)
            {
                Rebuild(true);
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox(
                "Shape this chunk's ground here. In the Scene view drag the coloured handles: green for hills, blue for hollows, cyan for streams and paths, " +
                "dark blue boxes for water, brown for peat and yellow for tracks. The red strip round the edge always stays flat so chunks join up. Keep tall things out of it.",
                MessageType.Info);

            if (!CanEdit)
            {
                DrawOpenButton();
                using (new EditorGUI.DisabledScope(true))
                {
                    DrawSections(false);
                }

                return;
            }

            EditorGUI.BeginChangeCheck();
            DrawSections(true);
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                Rebuild(true);
            }

            DrawStatus();
            EditorGUILayout.Space();
            if (GUILayout.Button(new GUIContent("Drop Selected Objects Onto The Ground", "Moves the selected rocks walls and other objects up or down so they rest on the ground. Use it after changing the hills.")))
            {
                int moved = MoorChunkTools.DropOntoGround(Ground, Selection.transforms);
                if (moved == 0)
                {
                    EditorUtility.DisplayDialog("Drop onto ground", "Select one or more objects inside this chunk first, such as a rock or the Cottage group.", "OK");
                }
            }

            if (GUILayout.Button(new GUIContent("Rebuild Ground", "Remakes the ground water and peat from the settings above. This happens by itself after every change.")))
            {
                Rebuild(true);
            }
        }

        private void DrawOpenButton()
        {
            MoorChunk prefab = MoorChunkTools.PrefabAssetOf(Ground.GetComponent<MoorChunk>());
            if (prefab == null)
            {
                EditorGUILayout.HelpBox("This is a generated preview copy. Edit the chunk itself in Assets/Prefabs/Moors/Chunks.", MessageType.Warning);
                return;
            }

            EditorGUILayout.HelpBox("Open the chunk to shape its ground. You can only drag the handles while the chunk is open.", MessageType.Warning);
            if (GUILayout.Button($"Open {prefab.name} To Edit", GUILayout.Height(30f)))
            {
                AssetDatabase.OpenAsset(prefab.gameObject);
            }
        }

        private void DrawSections(bool editable)
        {
            Section("Hills And Hollows", "hills", "Drag the ball to move one, the dot on its ring to spread it out and the arrow to raise or lower it. Negative height makes a hollow.");
            if (editable)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add Hill"))
                    {
                        AddItem("Add Hill", () => Ground.hills.Add(new MoorGround.Hill { position = SpotNearView(), spread = 6f, height = 1.2f }));
                    }

                    if (GUILayout.Button("Add Hollow"))
                    {
                        AddItem("Add Hollow", () => Ground.hills.Add(new MoorGround.Hill { position = SpotNearView(), spread = 6f, height = -1f }));
                    }
                }

                for (int i = 0; i < Ground.hills.Count; i++)
                {
                    MoorGround.Hill hill = Ground.hills[i];
                    float limited = MoorGround.LimitedHeight(hill);
                    if (!Mathf.Approximately(limited, hill.height))
                    {
                        EditorGUILayout.HelpBox($"Element {i} is only {Mathf.Abs(limited):F1} m {(hill.height > 0f ? "tall" : "deep")} because it is narrow. Give it more Spread to go further.", MessageType.None);
                    }
                }
            }

            Section("Streams And Sunken Paths", "streamsAndPaths", "A long dip through a line of points. Drag the points in the Scene view.");
            if (editable)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add Stream Or Path"))
                    {
                        Vector2 at = SpotNearView();
                        AddItem("Add Stream", () => Ground.streamsAndPaths.Add(new MoorGround.Channel
                        {
                            label = "Stream",
                            points = new List<Vector2> { at + new Vector2(-6f, -3f), at, at + new Vector2(6f, 3f) }
                        }));
                    }

                    using (new EditorGUI.DisabledScope(Ground.streamsAndPaths.Count == 0))
                    {
                        if (GUILayout.Button(new GUIContent("Add Point To Last", "Adds another point to the end of the last stream or path.")))
                        {
                            AddItem("Add Point", () => ExtendLine(Ground.streamsAndPaths[Ground.streamsAndPaths.Count - 1].points));
                        }
                    }
                }
            }

            Section("Water", "water", "Water fills the ground inside its box wherever the ground dips below the water level. Put it over a hollow or a stream.");
            if (editable && GUILayout.Button("Add Water"))
            {
                AddItem("Add Water", () => Ground.water.Add(new MoorGround.Pool { label = $"Pool {Ground.water.Count + 1}", centre = SpotNearView(), size = new Vector2(12f, 12f), waterLevel = -0.5f }));
            }

            Section("Peat Patches", "peatPatches", "Dark boggy patches that follow the ground.");
            if (editable && GUILayout.Button("Add Peat Patch"))
            {
                AddItem("Add Peat", () => Ground.peatPatches.Add(new MoorGround.Patch { centre = SpotNearView(), size = new Vector2(3f, 2f) }));
            }

            Section("Tracks", "tracks", "Worn tracks that follow the ground along a line of points.");
            if (editable)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add Track"))
                    {
                        Vector2 at = SpotNearView();
                        AddItem("Add Track", () => Ground.tracks.Add(new MoorGround.Track { points = new List<Vector2> { at + new Vector2(-6f, 0f), at + new Vector2(6f, 0f) } }));
                    }

                    using (new EditorGUI.DisabledScope(Ground.tracks.Count == 0))
                    {
                        if (GUILayout.Button(new GUIContent("Add Point To Last", "Adds another point to the end of the last track.")))
                        {
                            AddItem("Add Point", () => ExtendLine(Ground.tracks[Ground.tracks.Count - 1].points));
                        }
                    }
                }
            }

            EditorGUILayout.Space();
            showMaterials = EditorGUILayout.Foldout(showMaterials, "Materials", true);
            if (showMaterials)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("groundMaterial"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("waterMaterial"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("peatMaterial"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("trackMaterial"));
            }
        }

        private void Section(string title, string property, string help)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(help, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(property), new GUIContent(title), true);
        }

        private void DrawStatus()
        {
            if (Ground.SlopeScale < 0.999f)
            {
                EditorGUILayout.HelpBox(
                    $"All the shapes are shrunk to {Ground.SlopeScale * 100f:F0}% so no slope is steeper than {MoorGround.MaxSlopeDegrees:F0} degrees, which the player can walk. " +
                    "Spread hills out or move them apart to keep them taller.",
                    MessageType.None);
            }
        }

        private void AddItem(string undoName, System.Action add)
        {
            Undo.RecordObject(Ground, undoName);
            add();
            serializedObject.Update();
            Rebuild(true);
        }

        private static void ExtendLine(List<Vector2> points)
        {
            Vector2 last = points.Count > 0 ? points[points.Count - 1] : Vector2.zero;
            Vector2 before = points.Count > 1 ? points[points.Count - 2] : last - Vector2.right * 5f;
            Vector2 next = last + (last - before).normalized * 5f;
            points.Add(next);
        }

        // Where the Scene view is looking so new shapes appear in sight
        private Vector2 SpotNearView()
        {
            float limit = Ground.SafeHalfSize - 2f;
            SceneView view = SceneView.lastActiveSceneView;
            Vector3 local = view != null ? Ground.transform.InverseTransformPoint(view.pivot) : Vector3.zero;
            return new Vector2(Mathf.Clamp(local.x, -limit, limit), Mathf.Clamp(local.z, -limit, limit));
        }

        private void Rebuild(bool save)
        {
            string key = Key;
            if (key == null)
            {
                return;
            }

            MoorGroundBuilder.Rebuild(Ground, key, save);
            EditorUtility.SetDirty(Ground);
            PrefabStage stage = PrefabStageUtility.GetPrefabStage(Ground.gameObject);
            if (stage != null)
            {
                EditorSceneManager.MarkSceneDirty(stage.scene);
            }

            pendingSave = !save;
        }

        private void SaveIfPending()
        {
            if (pendingSave && target != null)
            {
                MoorGroundBuilder.SaveMeshes(Ground);
            }

            pendingSave = false;
        }

        private void OnSceneGUI()
        {
            if (!CanEdit)
            {
                return;
            }

            MoorGround ground = Ground;
            labelStyle ??= new GUIStyle(EditorStyles.whiteBoldLabel) { alignment = TextAnchor.MiddleCenter };
            Handles.matrix = ground.transform.localToWorldMatrix;
            DrawEdgeStrip(ground);

            bool changed = false;
            for (int i = 0; i < ground.hills.Count; i++)
            {
                changed |= HillHandles(ground, ground.hills[i], i);
            }

            for (int i = 0; i < ground.streamsAndPaths.Count; i++)
            {
                MoorGround.Channel channel = ground.streamsAndPaths[i];
                changed |= LineHandles(ground, channel.points, StreamColour, string.IsNullOrEmpty(channel.label) ? "Stream" : channel.label, 0f);
            }

            for (int i = 0; i < ground.water.Count; i++)
            {
                changed |= WaterHandles(ground, ground.water[i]);
            }

            for (int i = 0; i < ground.peatPatches.Count; i++)
            {
                changed |= PatchHandles(ground, ground.peatPatches[i]);
            }

            for (int i = 0; i < ground.tracks.Count; i++)
            {
                changed |= LineHandles(ground, ground.tracks[i].points, TrackColour, "Track", MoorGround.SurfaceLift);
            }

            if (changed)
            {
                // Remade live while dragging and only written to disk when the drag ends
                Rebuild(false);
                Repaint();
            }

            if (pendingSave && GUIUtility.hotControl == 0)
            {
                SaveIfPending();
            }
        }

        private static Vector3 OnGround(MoorGround ground, Vector2 spot, float lift = 0.05f)
        {
            return new Vector3(spot.x, ground.MeshHeight(spot.x, spot.y) + lift, spot.y);
        }

        private void DrawEdgeStrip(MoorGround ground)
        {
            float half = ground.Size * 0.5f;
            float inner = half - ground.SeamWidth;
            const float y = 0.06f;
            Vector3[][] strips =
            {
                new[] { new Vector3(-half, y, inner), new Vector3(half, y, inner), new Vector3(half, y, half), new Vector3(-half, y, half) },
                new[] { new Vector3(-half, y, -half), new Vector3(half, y, -half), new Vector3(half, y, -inner), new Vector3(-half, y, -inner) },
                new[] { new Vector3(-half, y, -inner), new Vector3(-inner, y, -inner), new Vector3(-inner, y, inner), new Vector3(-half, y, inner) },
                new[] { new Vector3(inner, y, -inner), new Vector3(half, y, -inner), new Vector3(half, y, inner), new Vector3(inner, y, inner) }
            };

            foreach (Vector3[] strip in strips)
            {
                Handles.DrawSolidRectangleWithOutline(strip, EdgeFill, Color.clear);
            }

            Handles.color = EdgeLine;
            Handles.DrawLine(new Vector3(-inner, y, -inner), new Vector3(inner, y, -inner));
            Handles.DrawLine(new Vector3(inner, y, -inner), new Vector3(inner, y, inner));
            Handles.DrawLine(new Vector3(inner, y, inner), new Vector3(-inner, y, inner));
            Handles.DrawLine(new Vector3(-inner, y, inner), new Vector3(-inner, y, -inner));
            Handles.Label(new Vector3(0f, 0.5f, half - ground.SeamWidth * 0.5f), "Flat edge strip: keep tall things out", labelStyle);
        }

        private bool HillHandles(MoorGround ground, MoorGround.Hill hill, int index)
        {
            bool changed = false;
            Vector3 centre = OnGround(ground, hill.position);
            float size = HandleUtility.GetHandleSize(centre);
            Handles.color = hill.height >= 0f ? HillColour : HollowColour;
            Handles.DrawWireDisc(centre, Vector3.up, hill.spread);
            Handles.Label(centre + Vector3.up * (size * 0.6f), $"{(hill.height >= 0f ? "Hill" : "Hollow")} {index}", labelStyle);

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.Slider2D(centre, Vector3.up, Vector3.right, Vector3.forward, size * 0.12f, Handles.SphereHandleCap, Vector2.zero);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(ground, "Move Hill");
                float limit = ground.Size * 0.5f;
                hill.position = new Vector2(Mathf.Clamp(moved.x, -limit, limit), Mathf.Clamp(moved.z, -limit, limit));
                changed = true;
            }

            Vector3 rim = centre + Vector3.right * hill.spread;
            EditorGUI.BeginChangeCheck();
            Vector3 stretched = Handles.Slider(rim, Vector3.right, HandleUtility.GetHandleSize(rim) * 0.08f, Handles.DotHandleCap, 0f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(ground, "Spread Hill");
                hill.spread = Mathf.Clamp(stretched.x - centre.x, 2f, 20f);
                changed = true;
            }

            EditorGUI.BeginChangeCheck();
            Vector3 raised = Handles.Slider(centre, Vector3.up, size * 0.8f, Handles.ArrowHandleCap, 0f);
            if (EditorGUI.EndChangeCheck())
            {
                // Each frame nudges the height towards where the arrow was dragged
                Undo.RecordObject(ground, "Raise Hill");
                float push = Mathf.Max(0.05f, ground.SlopeScale * ground.EdgeFade(hill.position.x, hill.position.y));
                float limit = hill.spread * MoorGround.MaxSteepness;
                hill.height = Mathf.Clamp(hill.height + (raised.y - centre.y) / push, -Mathf.Min(6f, limit), Mathf.Min(6f, limit));
                changed = true;
            }

            return changed;
        }

        private bool LineHandles(MoorGround ground, List<Vector2> points, Color colour, string label, float lift)
        {
            if (points == null || points.Count == 0)
            {
                return false;
            }

            bool changed = false;
            Handles.color = colour;
            Vector3[] line = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                line[i] = OnGround(ground, points[i], lift + 0.05f);
            }

            Handles.DrawAAPolyLine(4f, line);
            Handles.Label(line[0] + Vector3.up * (HandleUtility.GetHandleSize(line[0]) * 0.6f), label, labelStyle);

            for (int i = 0; i < points.Count; i++)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.Slider2D(line[i], Vector3.up, Vector3.right, Vector3.forward, HandleUtility.GetHandleSize(line[i]) * 0.1f, Handles.SphereHandleCap, Vector2.zero);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(ground, "Move Point");
                    float limit = ground.Size * 0.5f;
                    points[i] = new Vector2(Mathf.Clamp(moved.x, -limit, limit), Mathf.Clamp(moved.z, -limit, limit));
                    changed = true;
                }
            }

            return changed;
        }

        private bool WaterHandles(MoorGround ground, MoorGround.Pool pool)
        {
            bool changed = false;
            float y = pool.waterLevel + 0.05f;
            Vector2 half = pool.size * 0.5f;
            Vector3[] box =
            {
                new Vector3(pool.centre.x - half.x, y, pool.centre.y - half.y),
                new Vector3(pool.centre.x - half.x, y, pool.centre.y + half.y),
                new Vector3(pool.centre.x + half.x, y, pool.centre.y + half.y),
                new Vector3(pool.centre.x + half.x, y, pool.centre.y - half.y)
            };

            Handles.DrawSolidRectangleWithOutline(box, new Color(WaterColour.r, WaterColour.g, WaterColour.b, 0.05f), WaterColour);
            Vector3 centre = new Vector3(pool.centre.x, y, pool.centre.y);
            Handles.color = WaterColour;
            Handles.Label(centre + Vector3.up * (HandleUtility.GetHandleSize(centre) * 0.6f), string.IsNullOrEmpty(pool.label) ? "Water" : pool.label, labelStyle);

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.Slider2D(centre, Vector3.up, Vector3.right, Vector3.forward, HandleUtility.GetHandleSize(centre) * 0.12f, Handles.CubeHandleCap, Vector2.zero);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(ground, "Move Water");
                pool.centre = new Vector2(moved.x, moved.z);
                changed = true;
            }

            Vector3 corner = box[2];
            EditorGUI.BeginChangeCheck();
            Vector3 dragged = Handles.Slider2D(corner, Vector3.up, Vector3.right, Vector3.forward, HandleUtility.GetHandleSize(corner) * 0.08f, Handles.DotHandleCap, Vector2.zero);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(ground, "Resize Water");
                pool.size = new Vector2(Mathf.Max(1f, Mathf.Abs(dragged.x - pool.centre.x) * 2f), Mathf.Max(1f, Mathf.Abs(dragged.z - pool.centre.y) * 2f));
                changed = true;
            }

            return changed;
        }

        private bool PatchHandles(MoorGround ground, MoorGround.Patch patch)
        {
            bool changed = false;
            Quaternion turn = Quaternion.Euler(0f, -patch.turn, 0f);
            Vector3[] outline = new Vector3[25];
            for (int k = 0; k < outline.Length; k++)
            {
                float angle = k * Mathf.PI * 2f / (outline.Length - 1);
                Vector3 offset = turn * new Vector3(Mathf.Cos(angle) * patch.size.x * 0.5f, 0f, Mathf.Sin(angle) * patch.size.y * 0.5f);
                outline[k] = OnGround(ground, patch.centre + new Vector2(offset.x, offset.z), 0.1f);
            }

            Handles.color = PeatColour;
            Handles.DrawAAPolyLine(3f, outline);
            Vector3 centre = OnGround(ground, patch.centre, 0.1f);
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.Slider2D(centre, Vector3.up, Vector3.right, Vector3.forward, HandleUtility.GetHandleSize(centre) * 0.1f, Handles.SphereHandleCap, Vector2.zero);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(ground, "Move Peat");
                patch.centre = new Vector2(moved.x, moved.z);
                changed = true;
            }

            Vector3 edge = turn * new Vector3(patch.size.x * 0.5f, 0f, patch.size.y * 0.5f);
            Vector3 cornerSpot = centre + edge;
            EditorGUI.BeginChangeCheck();
            Vector3 dragged = Handles.Slider2D(cornerSpot, Vector3.up, Vector3.right, Vector3.forward, HandleUtility.GetHandleSize(cornerSpot) * 0.07f, Handles.DotHandleCap, Vector2.zero);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(ground, "Resize Peat");
                Vector3 local = Quaternion.Inverse(turn) * (dragged - centre);
                patch.size = new Vector2(Mathf.Max(0.5f, Mathf.Abs(local.x) * 2f), Mathf.Max(0.5f, Mathf.Abs(local.z) * 2f));
                changed = true;
            }

            return changed;
        }
    }
}
