using System;
using System.IO;
using SyncLib.Crafting;
using UnityEngine;
using UnityEngine.Rendering;

namespace HangGlider
{
    internal static class GliderWorkbenchGeometry
    {
        internal static WorkbenchStage[] LoadStages()
        {
            var stream = typeof(GliderWorkbenchGeometry).Assembly.GetManifestResourceStream("HangGlider.Resources.workbench");
            if (stream == null) throw new InvalidDataException("Hang glider workbench geometry resource missing");

            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadInt32() != 1 || reader.ReadInt32() != GliderMaterialState.Count)
                    throw new InvalidDataException("Invalid hang glider workbench geometry header");

                var stages = new WorkbenchStage[GliderMaterialState.Count];
                for (int index = 0; index < stages.Length; index++)
                {
                    var preview = ReadMesh(reader, "Hang glider assembly " + index);
                    var collision = ReadMesh(reader, "Hang glider assembly acceptance");
                    stages[index] = GliderCrafting.CreateStage(index, preview, collision);
                }
                if (stream.Position != stream.Length)
                    throw new InvalidDataException("Unexpected data after hang glider workbench geometry");
                return stages;
            }
        }

        static Mesh ReadMesh(BinaryReader reader, string name)
        {
            var vertices = ReadArray(reader, 100000, () => ReadVector(reader));
            var normals = ReadArray(reader, vertices.Length, () => ReadVector(reader));
            var uv = ReadArray(reader, vertices.Length, () => new Vector2(reader.ReadSingle(), reader.ReadSingle()));
            var colors = ReadArray(reader, vertices.Length,
                () => new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte()));
            var triangles = ReadArray(reader, 300000, reader.ReadInt32);

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            if (normals.Length != 0) mesh.normals = normals;
            if (uv.Length != 0) mesh.uv = uv;
            if (colors.Length != 0) mesh.colors32 = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3 ReadVector(BinaryReader reader)
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        static T[] ReadArray<T>(BinaryReader reader, int limit, Func<T> read)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > limit)
                throw new InvalidDataException("Invalid hang glider workbench geometry array length");

            var values = new T[count];
            for (int index = 0; index < count; index++) values[index] = read();
            return values;
        }
    }
}
