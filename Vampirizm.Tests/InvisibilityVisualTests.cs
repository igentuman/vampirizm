using UnityEngine;
using Vampirizm;
using Vampirizm.Abilities;
using Jotunn.Managers;
using SoftReferenceableAssets;
using Object = UnityEngine.Object;

internal static class InvisibilityVisualTests
{
    internal static readonly (string Name, Action Run)[] Cases =
    {
        ("Visibility: twenty toggles restore exact originals and release callbacks", () => Run(f =>
        {
            for (int i = 0; i < 20; i++)
            {
                f.Visual.SetActive(true);
                Check(f.Body.sharedMaterials[0] == f.Original);
                f.Camera.Begin();
                Material ghost = f.Body.sharedMaterials[0];
                Check(ghost != f.Original && ghost.shader.name == "Custom/Fallen Warrior");
                f.Camera.End();
                Check(f.Body.sharedMaterials[0] == f.Original);
                f.Visual.SetActive(false);
                Check(ghost.Destroyed && !f.Original.Destroyed && Camera.Subscribers == 0);
            }
        })),
        ("Visibility: a Unity-instantiated ghost never becomes the restoration target", () => Run(f =>
        {
            f.Camera.Begin();
            Material assignedGhost = f.Body.sharedMaterials[0];
            Material instancedGhost = f.Body.materials[0];
            Check(instancedGhost != assignedGhost);
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == f.Original);
            f.Camera.Begin();
            f.Visual.SetActive(false);
            Check(f.Body.sharedMaterials[0] == f.Original && !f.Original.Destroyed);
            Object.Destroy(instancedGhost); // The caller owns any extra Unity instances.
        })),
        ("Visibility: equipment replacement and texture edits survive invisibility", () => Run(f =>
        {
            f.Camera.Begin();
            f.Camera.End();
            var armor = new Material(f.Original);
            var texture = new Texture();
            armor.SetTexture("_ChestTex", texture);
            f.Body.sharedMaterials = new[] { armor };
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0].GetTexture("_ChestTex") == texture);
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == armor);
            texture = new Texture();
            armor.SetTexture("_ChestTex", texture);
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0].GetTexture("_ChestTex") == texture);
            f.Visual.SetActive(false);
            Check(f.Body.sharedMaterials[0] == armor && !armor.Destroyed);
        })),
        ("Visibility: nested cameras retain ghosts until the outer render finishes", () => Run(f =>
        {
            var reflection = new Camera();
            f.Camera.Begin();
            Material ghost = f.Body.sharedMaterials[0];
            reflection.Begin();
            reflection.End();
            Check(f.Body.sharedMaterials[0] == ghost);
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == f.Original);
        })),
        ("Visibility: ending in a render is immediate and idempotent", () => Run(f =>
        {
            f.Camera.Begin();
            f.Visual.SetActive(false);
            f.Visual.SetActive(false);
            f.Camera.End();
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0] == f.Original && Camera.Subscribers == 0);
        })),
        ("Visibility: an interrupted render restores on the next frame", () => Run(f =>
        {
            f.Camera.Begin();
            Time.frameCount++;
            f.Visual.RecoverFrame();
            Check(f.Body.sharedMaterials[0] == f.Original);
            f.Camera.Begin();
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == f.Original);
        })),
        ("Visibility: repeated pre-cull cannot capture ghosts as originals", () => Run(f =>
        {
            f.Camera.Begin();
            f.Camera.Begin();
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == f.Original);
        })),
        ("Visibility: equipment writes after an aborted camera reach the originals", () => Run(f =>
        {
            f.Camera.Begin();
            f.Visual.BeforeEquipmentUpdate();
            Check(f.Body.sharedMaterials[0] == f.Original);
            Material updated = f.Body.materials[0];
            var texture = new Texture();
            updated.SetTexture("_ChestTex", texture);
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0].GetTexture("_ChestTex") == texture);
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == updated);
        })),
        ("Visibility: cleanup works after the local player reference changes", () => Run(f =>
        {
            f.Camera.Begin();
            Player.m_localPlayer = new Player();
            f.Visual.RecoverFrame();
            Check(f.Body.sharedMaterials[0] == f.Original && Camera.Subscribers == 0);
        })),
        ("Visibility: destroyed renderers still release their ghost materials", () => Run(f =>
        {
            f.Camera.Begin();
            Material ghost = f.Body.sharedMaterials[0];
            Object.Destroy(f.Body);
            f.Visual.SetActive(false);
            Check(ghost.Destroyed && !f.Original.Destroyed);
        })),
        ("Visibility: detached equipment releases cached materials", () => Run(f =>
        {
            f.Camera.Begin();
            Material ghost = f.Body.sharedMaterials[0];
            f.Camera.End();
            f.Player.Renderers.Clear();
            f.Camera.Begin();
            f.Camera.End();
            Check(ghost.Destroyed && f.Body.sharedMaterials[0] == f.Original);
        })),
        ("Visibility: a partial render failure restores all modified renderers", () => Run(f =>
        {
            var second = new SkinnedMeshRenderer { sharedMaterials = new[] { f.Original }, FailOnNextAssignment = true };
            f.Player.Renderers.Add(second);
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0] == f.Original && second.sharedMaterials[0] == f.Original);
            Check(Camera.Subscribers == 0 && Plugin.Warnings.Count == 1);
        })),
        ("Visibility: missing shaders preserve the owner's model", () => Run(f =>
        {
            f.Camera.Begin();
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == f.Original && Plugin.Warnings.Count == 1);
        }, _ => Shader.Available.Clear())),
        ("Visibility: supported Standard fallback restores the original alpha", () => Run(f =>
        {
            f.Camera.Begin();
            Material ghost = f.Body.sharedMaterials[0];
            Check(ghost.shader.name == "Standard TwoSided" && ghost.GetColor("_Color").a == 0.38f);
            Check(ghost.GetInt("_ZWrite") == 0 && ghost.shaderKeywords.Contains("_ALPHABLEND_ON"));
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == f.Original && f.Original.GetColor("_SkinColor").a == 1f);
        }, _ =>
        {
            Shader.Available["Custom/Fallen Warrior"].isSupported = false;
            Shader.Available["Standard TwoSided"] = new Shader("Standard TwoSided", "_Color");
        })),
        ("Visibility: unloaded spirit material works when Shader.Find returns null", () => Run(f =>
        {
            Check(Shader.Find("Custom/Fallen Warrior") == null);
            // The resource must be loaded before entering the camera callback.
            Check(f.SpiritAsset!.Loads == 1 && f.SpiritAsset.References == 1);
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0] != f.Original);
            Check(f.Body.sharedMaterials[0].shader == f.SpiritAsset.Value.shader);
            f.Camera.End();
            f.Visual.SetActive(false);
            Check(f.Body.sharedMaterials[0] == f.Original);
            Check(f.SpiritAsset.Releases == 1 && f.SpiritAsset.References == 0);
            Check(!f.SpiritAsset.Value.Destroyed && Plugin.Warnings.Count == 0);
        }, RegisterUnloadedSpirit)),
        ("Visibility: resource lease outlives ghost materials and balances twenty toggles", () => Run(f =>
        {
            var ghosts = new List<Material>();
            f.SpiritAsset!.OnRelease = () =>
            {
                Check(f.Body.sharedMaterials[0] == f.Original);
                Check(ghosts.All(material => material.Destroyed));
            };
            for (int i = 0; i < 20; i++)
            {
                f.Visual.SetActive(true);
                f.Camera.Begin();
                ghosts.Add(f.Body.sharedMaterials[0]);
                f.Visual.SetActive(false);
                Check(f.SpiritAsset.References == 0);
            }
            Check(f.SpiritAsset.Loads == 20 && f.SpiritAsset.Releases == 20);
        }, RegisterUnloadedSpirit)),
        ("Visibility: early activation waits for the game's asset loader", () => Run(f =>
        {
            Check(f.SpiritAsset!.Loads == 0 && Plugin.Warnings.Count == 0);
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0] == f.Original);
            f.Camera.End();
            AssetManager.Instance.Ready = true;
            f.Visual.SetActive(true); // Next owner Update, before rendering.
            Check(f.SpiritAsset.Loads == 1);
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0] != f.Original);
            f.Camera.End();
        }, f => { RegisterUnloadedSpirit(f); AssetManager.Instance.Ready = false; })),
        ("Visibility: failed resource loads are released and are not retried every frame", () => Run(f =>
        {
            for (int i = 0; i < 5; i++)
            {
                f.Visual.SetActive(true);
                f.Camera.Begin();
                f.Camera.End();
            }
            Check(f.Body.sharedMaterials[0] == f.Original && f.SpiritAsset!.Loads == 1);
            Check(Plugin.Warnings.Count == 1 && Plugin.Warnings[0].Contains("load=Failed"));
            f.Visual.SetActive(false);
            Check(f.SpiritAsset!.References == 0 && f.SpiritAsset.Releases == 1);
        }, f => { RegisterUnloadedSpirit(f); f.SpiritAsset!.Result = LoadResult.Failed; })),
        ("Visibility: unsupported spirit shader is reported and its lease is released", () => Run(f =>
        {
            f.Camera.Begin();
            f.Camera.End();
            Check(f.Body.sharedMaterials[0] == f.Original);
            Check(Plugin.Warnings.Count == 1 && Plugin.Warnings[0].Contains("supported=False"));
            f.Visual.SetActive(false);
            Check(f.SpiritAsset!.References == 0);
        }, f => { RegisterUnloadedSpirit(f); f.SpiritAsset!.Value.shader.isSupported = false; })),
        ("Visibility: particles are hidden during renders, not ghosted, and restored", () => Run(f =>
        {
            var particles = new ParticleSystemRenderer { sharedMaterials = new[] { f.Original } };
            var preHidden = new ParticleSystemRenderer { sharedMaterials = new[] { f.Original }, forceRenderingOff = true };
            f.Player.Renderers.Add(particles);
            f.Player.Renderers.Add(preHidden);
            f.Camera.Begin();
            Check(particles.forceRenderingOff && particles.sharedMaterials[0] == f.Original);
            Check(f.Body.sharedMaterials[0] != f.Original);
            f.Camera.End();
            Check(!particles.forceRenderingOff && preHidden.forceRenderingOff);
            f.Camera.Begin();
            f.Visual.SetActive(false);
            Check(!particles.forceRenderingOff && preHidden.forceRenderingOff);
            Check(particles.sharedMaterials[0] == f.Original);
        })),
        ("Visibility: render failures restore originals before releasing the bundle", () => Run(f =>
        {
            f.Player.Renderers.Add(new SkinnedMeshRenderer { sharedMaterials = new[] { f.Original }, FailOnNextAssignment = true });
            f.Camera.Begin();
            Check(f.Body.sharedMaterials[0] == f.Original);
            Check(f.SpiritAsset!.References == 0 && Camera.Subscribers == 0);
        }, RegisterUnloadedSpirit))
    };

    private sealed class Fixture
    {
        internal readonly Player Player = new();
        internal readonly Renderer Body = new SkinnedMeshRenderer();
        internal readonly Material Original = new(new Shader("Custom/Player", "_SkinColor", "_ChestTex"));
        internal readonly Camera Camera = new();
        internal readonly InvisibilityVisual Visual;
        internal TestAsset<Material>? SpiritAsset;
        internal Fixture()
        {
            Check(Camera.Subscribers == 0);
            Shader.Available.Clear();
            Shader.Available["Custom/Fallen Warrior"] = new Shader("Custom/Fallen Warrior", "_SkinColor", "_ChestTex", "_TintColor");
            AssetManager.Instance.Reset();
            Plugin.Warnings.Clear();
            Plugin.Messages.Clear();
            Player.m_localPlayer = Player;
            Body.sharedMaterials = new[] { Original };
            Player.Renderers.Add(Body);
            Visual = new InvisibilityVisual(Player);
        }
    }

    private static void Run(Action<Fixture> test, Action<Fixture>? prepare = null)
    {
        var fixture = new Fixture();
        try
        {
            prepare?.Invoke(fixture);
            fixture.Visual.SetActive(true);
            test(fixture);
        }
        finally { fixture.Visual.SetActive(false); }
    }

    private static void RegisterUnloadedSpirit(Fixture fixture)
    {
        Shader.Available.Clear();
        var shader = new Shader("Custom/Fallen Warrior", "_SkinColor", "_ChestTex", "_TintColor");
        fixture.SpiritAsset = AssetManager.Instance.Register("FallenWarrior", new Material(shader));
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new Exception("Visibility lifecycle assertion failed");
    }
}
