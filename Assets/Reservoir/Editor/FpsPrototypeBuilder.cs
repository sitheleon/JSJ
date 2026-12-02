using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Reservoir.Editor
{
    public static class FpsPrototypeBuilder
    {
        public const string ScenePath = "Assets/Scenes/Prototype_FPS.unity";
        private const string Root = "Assets/Reservoir";
        private static Transform architecture;
        private static Transform trials;
        private static Transform lighting;
        private static Transform details;

        [MenuItem("Reservoir/Open or Create FPS Prototype")]
        public static void Create()
        {
            if (Application.isPlaying)
                throw new InvalidOperationException("Create the prototype in Edit Mode.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save pending scene edits before creating the prototype.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }

            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Prefabs");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Prototype_FPS";
            architecture = new GameObject("Architecture").transform;
            trials = new GameObject("Movement Tests").transform;
            lighting = new GameObject("Lighting").transform;
            details = new GameObject("Markings and Signage").transform;

            var concrete = Material("Concrete", new Color(.28f, .34f, .34f), .14f);
            var dark = Material("Painted Steel", new Color(.07f, .13f, .14f), .35f, .45f);
            var floor = Material("Floor", new Color(.18f, .23f, .24f), .22f);
            var yellow = Material("Safety Ochre", new Color(.80f, .55f, .12f), .25f);
            var teal = Material("Test Blocks", new Color(.14f, .38f, .38f), .22f);
            var white = Material("Light Strip", new Color(.63f, .88f, .79f), .2f, 0f, true);

            Box("Foundation", new Vector3(0, -.25f, 0), new Vector3(24, .5f, 32), floor, architecture);
            Box("Wall West", new Vector3(-12.25f, 2.5f, 0), new Vector3(.5f, 5, 33), concrete, architecture);
            Box("Wall East", new Vector3(12.25f, 2.5f, 0), new Vector3(.5f, 5, 33), concrete, architecture);
            Box("Wall North", new Vector3(0, 2.5f, 16.25f), new Vector3(24, 5, .5f), concrete, architecture);
            Box("Wall South", new Vector3(0, 2.5f, -16.25f), new Vector3(24, 5, .5f), concrete, architecture);
            Box("Ceiling", new Vector3(0, 5.25f, 0), new Vector3(24, .5f, 32), concrete, architecture);

            for (int i = 0; i < 5; i++)
            {
                float z = -12 + i * 6;
                Box("Beam " + i, new Vector3(0, 4.7f, z), new Vector3(24, .35f, .35f), dark, architecture);
                foreach (float x in new[] { -11.7f, 11.7f })
                    Box("Column", new Vector3(x, 2.5f, z), new Vector3(.45f, 5, .5f), dark, architecture);
                foreach (float x in new[] { -5f, 5f })
                {
                    Box("Fluorescent Housing", new Vector3(x, 4.65f, z), new Vector3(2.6f, .18f, .5f), dark, lighting);
                    Box("Fluorescent Diffuser", new Vector3(x, 4.53f, z), new Vector3(2.3f, .06f, .32f), white, lighting);
                }
                var lamp = new GameObject("Ceiling Light " + i).AddComponent<Light>();
                lamp.transform.SetParent(lighting);
                lamp.transform.position = new Vector3(0, 4.4f, z);
                lamp.type = LightType.Point;
                lamp.color = new Color(.68f, .84f, .78f);
                lamp.range = 15f;
                lamp.intensity = 3f;
                lamp.shadows = LightShadows.None;
            }

            // 0.25 m risers are below the CharacterController's 0.30 m step offset.
            for (int i = 0; i < 4; i++)
            {
                float height = .25f * (i + 1);
                Box("Stair " + (i + 1) + " - " + height + "m",
                    new Vector3(-7, height / 2, 1 + i), new Vector3(3, height, 1), teal, trials);
                Box("Stair Edge", new Vector3(-7, height + .008f, .56f + i),
                    new Vector3(3, .015f, .08f), yellow, details, false);
            }
            Box("Raised Landing", new Vector3(-7, .5f, 5.5f), new Vector3(3, 1, 2), teal, trials);
            Box("Jump Block 0.55m", new Vector3(6, .275f, 1), new Vector3(2, .55f, 2), teal, trials);
            Box("Jump Block 0.95m", new Vector3(6, .475f, 5), new Vector3(2, .95f, 2), teal, trials);
            Box("Collision Wall", new Vector3(0, 1.5f, 11), new Vector3(5, 3, .5f), dark, trials);
            Box("Low Ceiling Test", new Vector3(-7, 2.3f, -5), new Vector3(3, .3f, 3), teal, trials);
            foreach (float x in new[] {-8.4f, -5.6f})
                Box("Canopy Support", new Vector3(x, 1.05f, -5), new Vector3(.15f, 2.1f, 3), dark, trials);

            for (int i = 0; i < 12; i++)
            {
                float z = -12 + 2 * i;
                foreach (float x in new[] { -2f, 2f })
                    Box("Lane Marker", new Vector3(x, .009f, z), new Vector3(.09f, .016f, .8f), yellow, details, false);
            }
            for (int i = 0; i < 3; i++)
            {
                var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pipe.name = "Service Pipe";
                pipe.transform.SetParent(details);
                pipe.transform.position = new Vector3(-11.35f + .38f * i, 3.6f, 0);
                pipe.transform.rotation = Quaternion.Euler(90, 0, 0);
                pipe.transform.localScale = new Vector3(.2f, 16, .2f);
                pipe.GetComponent<Renderer>().sharedMaterial = dark;
            }

            Label("RESERVOIR  /  01", new Vector3(0, 3.8f, 15.93f), .12f, Color.white);
            Label("CHARACTER CONTROLLER TEST BAY", new Vector3(0, 3.1f, 15.92f), .038f, new Color(.7f,.84f,.8f));
            Label("W A S D   MOVE     |     SHIFT   RUN\nSPACE   JUMP     |     MOUSE   LOOK\nESC   RELEASE CURSOR   /   CLICK TO RESUME",
                new Vector3(0, 2.2f, 10.72f), .036f, new Color(.85f,.9f,.83f));
            Label("01 / STAIRS", new Vector3(-7, 2.1f, 6.45f), .052f, Color.white);
            Label("02 / JUMP", new Vector3(6, 2.1f, 6.45f), .052f, Color.white);
            Label("0.55 m       0.95 m", new Vector3(6, 1.6f, 6.45f), .03f, new Color(.8f,.8f,.65f));

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.23f, .3f, .32f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.09f, .14f, .15f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = .012f;
            RenderSettings.skybox = null;

            var player = new GameObject("FirstPersonPlayer");
            player.transform.position = new Vector3(0, .05f, -11f);
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = .32f;
            controller.center = new Vector3(0, .9f, 0);
            controller.stepOffset = .3f;
            controller.slopeLimit = 45f;
            controller.skinWidth = .03f;
            controller.minMoveDistance = 0f;

            var cameraObject = new GameObject("PlayerCamera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0, 1.65f, 0);
            var camera = cameraObject.GetComponent<Camera>();
            camera.fieldOfView = 75f;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            var fps = player.AddComponent<ReservoirFirstPersonController>();
            var serialized = new SerializedObject(fps);
            serialized.FindProperty("playerCamera").objectReferenceValue = camera;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAssetAndConnect(player, Root + "/Prefabs/FirstPersonPlayer.prefab", InteractionMode.AutomatedAction);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Prototype scene save failed.");
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0, 1, 0), Quaternion.Euler(35, 25, 0), 30f);
        }

        private static GameObject Box(string name, Vector3 position, Vector3 scale, Material material, Transform parent, bool collider = true)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent);
            obj.transform.position = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj;
        }

        private static void Label(string text, Vector3 position, float size, Color color)
        {
            var obj = new GameObject(text.Split('\n')[0]);
            obj.transform.SetParent(details);
            obj.transform.position = position;
            var mesh = obj.AddComponent<TextMesh>();
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.GetComponent<Renderer>().sharedMaterial = mesh.font.material;
            mesh.text = text;
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
        }

        private static Material Material(string name, Color color, float smoothness, float metallic = 0f, bool emission = false)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader is required.");
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
