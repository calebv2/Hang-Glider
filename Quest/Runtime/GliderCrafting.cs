using System;
using Il2CppAlta;
using Il2CppAlta.Crafting;
using Il2CppAlta.Networking;
using Il2CppAlta.Pages;
using MelonLoader;
using SyncLib.Crafting;
using UnityEngine;

namespace HangGlider
{
    internal static class GliderCrafting
    {
        internal const string PageName = "ATT_HangGliderRecipe";
        private static Glyph recipeGlyph;

        internal static void Register(MelonMod owner, WorkbenchStage[] stages, NetworkPrefab result)
        {
            var definition = new WorkbenchRecipeDefinition
            {
                Key = "HangGlider/Workbench/v1",
                PagePrefabName = PageName,
                Result = result,
                ResultGlyph = CreateGlyph(),
                Stages = stages
            };
            definition.SpawnOffset.position = new Vector3(0, 0.42f, 0);
            WorkbenchRecipeRegistry.Register(owner, definition);
        }

        internal static WorkbenchStage CreateStage(int index, Mesh mesh, Mesh collisionMesh)
        {
            return new WorkbenchStage
            {
                IngredientPrefabHash = index < 4 ? 61674u : index < 8 ? 34570u : 43836u,
                Level = index < 4 ? 0 : index < 8 ? 1 : 2,
                Mesh = mesh,
                CollisionMesh = collisionMesh,
                ResultPartHash = index + 1,
                FailureHealth = 5
            };
        }
        private static Glyph CreateGlyph()
        {
            const uint hash = 49373;
            var glyphs = HashedGeneralValue<Glyph>.items;
            if (glyphs.TryGetValue(hash, out var existing))
            {
                if (existing != null && existing == recipeGlyph)
                    return existing;
                throw new InvalidOperationException("Hang glider glyph hash collision.");
            }

            if (recipeGlyph == null)
            {
                recipeGlyph = ScriptableObject.CreateInstance(Il2CppType.Of<Glyph>()).Cast<Glyph>();
                recipeGlyph.name = "Hang glider";
                recipeGlyph.hash = (int)hash;
                recipeGlyph.sprite = DrawGlyphSprite();
            }
            glyphs.Add(hash, recipeGlyph);
            HashedGeneralValue<Glyph>.itemsByName = null;
            return recipeGlyph;
        }

        private static Sprite DrawGlyphSprite()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            void Line(Vector2 start, Vector2 end, float radius)
            {
                var delta = end - start;
                float length = delta.sqrMagnitude;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var point = new Vector2(x + 0.5f, y + 0.5f);
                    float along = length == 0 ? 0 : Mathf.Clamp01(Vector2.Dot(point - start, delta) / length);
                    float alpha = Mathf.Clamp01(radius + 0.6f - Vector2.Distance(point, start + delta * along));
                    int index = y * size + x;
                    byte value = (byte)Mathf.RoundToInt(alpha * 255);
                    if (value > pixels[index].a)
                        pixels[index] = new Color32(40, 28, 17, value);
                }
            }

            var nose = new Vector2(64, 111);
            var left = new Vector2(7, 57);
            var right = new Vector2(121, 57);
            var frame = new Vector2(64, 61);
            var leftGrip = new Vector2(42, 18);
            var rightGrip = new Vector2(86, 18);
            Line(nose, left, 2);
            Line(nose, right, 2);
            Line(left, right, 2);
            Line(nose, new Vector2(64, 59), 1.5f);
            Line(nose, new Vector2(36, 57), 1);
            Line(nose, new Vector2(92, 57), 1);
            Line(frame, leftGrip, 2);
            Line(frame, rightGrip, 2);
            Line(leftGrip, rightGrip, 2);
            Line(left, leftGrip, 0.7f);
            Line(right, rightGrip, 0.7f);

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Hang glider recipe ink" };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100);
        }
    }
}
