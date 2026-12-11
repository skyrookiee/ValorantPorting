using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ValorantPorting.Export.Unreal;

// Minimal binary glTF writer for source collision hulls. Unreal's glTF/Interchange path is already used for the
// visual meshes, so collision evidence travels through the same, validated importer. Positions are converted from
// Unreal centimetres (X, Y, Z) to glTF metres (X, Z, Y), matching CUE4Parse's glTF exporter.
internal static class CollisionHullGltf
{
    public static void Write(string path, IReadOnlyList<(double X, double Y, double Z)> points,
        IReadOnlyList<int> indices)
    {
        if (points.Count < 3 || indices.Count < 3) throw new InvalidOperationException("empty collision hull");

        var count = points.Count;
        var positions = new float[count * 3];
        var normals = new float[count * 3];
        var centerX = 0.0;
        var centerY = 0.0;
        var centerZ = 0.0;
        foreach (var point in points)
        {
            centerX += point.X;
            centerY += point.Y;
            centerZ += point.Z;
        }
        centerX /= count;
        centerY /= count;
        centerZ /= count;

        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
        for (var index = 0; index < count; index++)
        {
            var point = points[index];
            // glTF is Y-up and metre-scaled; Unreal is Z-up and centimetre-scaled.
            var x = (float)(point.X * 0.01);
            var y = (float)(point.Z * 0.01);
            var z = (float)(point.Y * 0.01);
            positions[index * 3] = x;
            positions[index * 3 + 1] = y;
            positions[index * 3 + 2] = z;
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            minZ = Math.Min(minZ, z);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
            maxZ = Math.Max(maxZ, z);

            // A convex hull is star-shaped around its centroid, so this is a stable outward normal even when the
            // source triangle winding is unknown.
            var nx = point.X - centerX;
            var ny = point.Z - centerZ;
            var nz = point.Y - centerY;
            var length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (length < 1e-9)
            {
                nx = 0;
                ny = 1;
                nz = 0;
                length = 1;
            }
            normals[index * 3] = (float)(nx / length);
            normals[index * 3 + 1] = (float)(ny / length);
            normals[index * 3 + 2] = (float)(nz / length);
        }

        var indicesBytes = new byte[indices.Count * 4];
        for (var index = 0; index < indices.Count; index++)
        {
            var value = indices[index];
            if (value < 0 || value >= count) throw new InvalidOperationException("collision index out of range");
            BitConverter.GetBytes(value).CopyTo(indicesBytes, index * 4);
        }

        var positionsBytes = new byte[positions.Length * 4];
        Buffer.BlockCopy(positions, 0, positionsBytes, 0, positionsBytes.Length);
        var normalsBytes = new byte[normals.Length * 4];
        Buffer.BlockCopy(normals, 0, normalsBytes, 0, normalsBytes.Length);

        var positionOffset = 0;
        var normalOffset = positionsBytes.Length;
        var indexOffset = normalOffset + normalsBytes.Length;
        var binaryLength = indexOffset + indicesBytes.Length;
        var paddedBinaryLength = (binaryLength + 3) & ~3;
        var binary = new byte[paddedBinaryLength];
        positionsBytes.CopyTo(binary, positionOffset);
        normalsBytes.CopyTo(binary, normalOffset);
        indicesBytes.CopyTo(binary, indexOffset);

        var json = new StringBuilder();
        json.Append('{');
        json.Append("\"asset\":{\"version\":\"2.0\",\"generator\":\"ValorantPorting collision hull\"},");
        json.Append("\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[{\"mesh\":0}],");
        json.Append("\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0,\"NORMAL\":1},\"indices\":2,\"mode\":4}]}],");
        json.Append("\"accessors\":[");
        json.Append("{\"bufferView\":0,\"componentType\":5126,\"count\":").Append(count)
            .Append(",\"type\":\"VEC3\",\"min\":[").Append(Format(minX)).Append(',').Append(Format(minY)).Append(',')
            .Append(Format(minZ)).Append("],\"max\":[").Append(Format(maxX)).Append(',').Append(Format(maxY)).Append(',')
            .Append(Format(maxZ)).Append("]},");
        json.Append("{\"bufferView\":1,\"componentType\":5126,\"count\":").Append(count)
            .Append(",\"type\":\"VEC3\"},");
        json.Append("{\"bufferView\":2,\"componentType\":5125,\"count\":").Append(indices.Count)
            .Append(",\"type\":\"SCALAR\"}],");
        json.Append("\"bufferViews\":[");
        json.Append("{\"buffer\":0,\"byteOffset\":").Append(positionOffset)
            .Append(",\"byteLength\":").Append(positionsBytes.Length).Append(",\"target\":34962},");
        json.Append("{\"buffer\":0,\"byteOffset\":").Append(normalOffset)
            .Append(",\"byteLength\":").Append(normalsBytes.Length).Append(",\"target\":34962},");
        json.Append("{\"buffer\":0,\"byteOffset\":").Append(indexOffset)
            .Append(",\"byteLength\":").Append(indicesBytes.Length).Append(",\"target\":34963}],");
        json.Append("\"buffers\":[{\"byteLength\":").Append(paddedBinaryLength).Append("}]}");
        var jsonBytes = Encoding.UTF8.GetBytes(json.ToString());
        var paddedJsonLength = (jsonBytes.Length + 3) & ~3;

        var totalLength = 12 + 8 + paddedJsonLength + 8 + paddedBinaryLength;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write(0x46546C67u); // glTF
        writer.Write(2u);
        writer.Write((uint)totalLength);
        writer.Write((uint)paddedJsonLength);
        writer.Write(0x4E4F534Au); // JSON
        writer.Write(jsonBytes);
        for (var index = jsonBytes.Length; index < paddedJsonLength; index++) writer.Write((byte)0x20);
        writer.Write((uint)paddedBinaryLength);
        writer.Write(0x004E4942u); // BIN\0
        writer.Write(binary);
    }

    private static string Format(float value) =>
        value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
}
