using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// -----------------------------------------------------------------------------
// FbxToXConverter
//
// The MonoGame content pipeline imports FBX 2011+ and DirectX .x files, but
// the original Galactik Wars models were exported as ASCII FBX 6.0 from Maya
// in 2008, which MonoGame's importer cannot read. This tool converts those
// FBX 6 files into DirectX .x text meshes so they can be built with the
// MonoGame XImporter.
//
// The converter:
//   - parses Mesh Model nodes (vertices, polygon indices, normals, UVs),
//   - unrolls polygon-vertex attributes into a split vertex list,
//   - fan-triangulates polygons,
//   - flips the V texture coordinate (v = 1 - v): the renderer samples the
//     hull atlases with V growing down from the top row of the image, which
//     is the opposite of the bottom-up UV space Maya exported. Without the
//     flip every hull shows its atlas upside down, which is easiest to spot
//     on the blue team's paint,
//   - bakes the node transform into a FrameTransformMatrix, so the bone
//     hierarchy matches what the original XNA pipeline produced,
//   - keeps the source materials: each hull is split into an atlas-textured
//     body plus flat-coloured cockpit and engine materials, so the .x gets one
//     material per source material and per-face material indices. Collapsing
//     them into a single atlas material paints the cockpit and engines with
//     whatever atlas art sits under their unused UVs, which is what made the
//     blue hulls look wrong while the red ones (whose cockpit UVs happen to
//     land on dark art) looked acceptable,
//   - writes a DirectX .x text file next to the source, referencing the
//     model texture from the Textures folder.
// -----------------------------------------------------------------------------

namespace FbxToXConverter
{
    class Program
    {
        static void Main(string[] args)
        {
            if (args.Length == 0)
            {
                Console.WriteLine("Usage: FbxToXConverter <input.fbx> [more.fbx ...]");
                Environment.Exit(1);
            }

            foreach (string path in args)
            {
                ConvertFile(path);
            }
        }

        static void ConvertFile(string path)
        {
            Console.WriteLine($"Converting {path} ...");

            string text = File.ReadAllText(path);

            // --- Parse Model nodes ---------------------------------------------
            List<FbxObject> meshes = new List<FbxObject>();

            Regex modelHeader = new Regex(
                @"\bModel:\s*""(?<name>[^""]*)"",\s*""(?<sub>[^""]*)""\s*(?=\{)",
                RegexOptions.Compiled);

            foreach (Match match in modelHeader.Matches(text))
            {
                string body = ExtractBlock(text, match.Index + match.Length);

                if (body != null &&
                    match.Groups[2].Value == "Mesh" &&
                    body.Contains("Vertices:"))
                {
                    meshes.Add(new FbxObject
                    {
                        Name = match.Groups[1].Value,
                        Body = body,
                    });
                }
            }

            if (meshes.Count == 0)
            {
                throw new InvalidDataException("No mesh found in " + path);
            }

            // --- Extract texture filename --------------------------------------
            string textureFile = ResolveTexture(path, text);

            // --- Build combined mesh -------------------------------------------
            List<float> outPositions = new List<float>();
            List<float> outNormals = new List<float>();
            List<float> outUvs = new List<float>();
            List<int[]> outFaces = new List<int[]>();
            List<int> outFaceMaterials = new List<int>();
            List<FbxMaterial> outMaterials = new List<FbxMaterial>();

            foreach (FbxObject mesh in meshes)
            {
                Vector3 translation = ReadLcl(mesh.Body, "Lcl Translation");
                Vector3 rotation = ReadLcl(mesh.Body, "Lcl Rotation");
                Vector3 scaling = ReadLcl(mesh.Body, "Lcl Scaling",
                                          new Vector3(1, 1, 1));

                AddGeometry(mesh.Body, mesh.Name, text, textureFile,
                            translation, rotation, scaling,
                            outPositions, outNormals, outUvs, outFaces,
                            outFaceMaterials, outMaterials);
            }

            // --- Write .x -------------------------------------------------------
            string output = BuildXFile(outPositions, outNormals, outUvs,
                                       outFaces, outFaceMaterials, outMaterials);

            string outputPath = Path.ChangeExtension(path, ".x");
            File.WriteAllText(outputPath, output, Encoding.ASCII);

            Console.WriteLine($"  vertices: {outPositions.Count / 3}, " +
                              $"faces: {outFaces.Count}, " +
                              $"materials: {outMaterials.Count}, " +
                              $"texture: {textureFile ?? "none"}");
            Console.WriteLine($"  wrote {outputPath}");
        }

        // -----------------------------------------------------------------------
        // Object model
        // -----------------------------------------------------------------------

        class FbxObject
        {
            public string Name;
            public string Body;
        }

        struct Vector3
        {
            public float X, Y, Z;

            public Vector3(float x, float y, float z)
            {
                X = x;
                Y = y;
                Z = z;
            }
        }

        /// <summary>
        /// Extracts the balanced { ... } block that starts after the given
        /// position.
        /// </summary>
        static string ExtractBlock(string text, int start)
        {
            int open = text.IndexOf('{', start);

            if (open < 0)
            {
                return null;
            }

            int depth = 0;

            for (int i = open; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;

                    if (depth == 0)
                    {
                        return text.Substring(open + 1, i - open - 1);
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Reads an "Lcl ..." property:
        /// Property: "Lcl Translation", "Lcl Translation", "A+",x,y,z
        /// </summary>
        static Vector3 ReadLcl(string body, string property, Vector3 fallback = default)
        {
            Match match = Regex.Match(body,
                $@"""{Regex.Escape(property)}""\s*,\s*(?:""[^""]*""\s*,\s*)*" +
                @"(?:""A\+"",|""A"",)?\s*" +
                @"(-?[\d.eE+-]+)\s*,\s*(-?[\d.eE+-]+)\s*,\s*(-?[\d.eE+-]+)");

            if (!match.Success)
            {
                return fallback;
            }

            return new Vector3
            {
                X = ParseFloat(match.Groups[1].Value),
                Y = ParseFloat(match.Groups[2].Value),
                Z = ParseFloat(match.Groups[3].Value),
            };
        }

        static float ParseFloat(string value)
        {
            return float.Parse(value,
                               System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture);
        }

        // -----------------------------------------------------------------------
        // Materials
        // -----------------------------------------------------------------------

        class FbxMaterial
        {
            public string Name;
            public Vector3 Diffuse = new Vector3(1, 1, 1);
            public Vector3 Specular = new Vector3(0, 0, 0);
            public Vector3 Emissive = new Vector3(0, 0, 0);
            public float SpecularPower = 18f;
            public string TextureFile;
        }

        /// <summary>
        /// Resolves the texture the model references into a path relative to the
        /// Models folder, matching on file name against the Textures folder.
        /// </summary>
        static string ResolveTexture(string path, string text)
        {
            Match textureMatch = Regex.Match(text,
                @"RelativeFilename:\s+""([^""]*)""");

            if (!textureMatch.Success)
            {
                return null;
            }

            string textureFile = textureMatch.Groups[1].Value;
            string name = Path.GetFileName(textureFile);
            string modelsDir = Path.GetDirectoryName(Path.GetFullPath(path));
            string texturesDir = Path.Combine(modelsDir, "..", "Textures");

            foreach (string candidate in Directory.GetFiles(texturesDir))
            {
                if (string.Equals(Path.GetFileName(candidate), name,
                                  StringComparison.OrdinalIgnoreCase))
                {
                    return $@"..\textures\{Path.GetFileName(candidate)}";
                }
            }

            return textureFile;
        }

        /// <summary>
        /// Reads the materials connected to one mesh model, in connection order,
        /// which is the order LayerElementMaterial indexes into.
        /// </summary>
        static List<FbxMaterial> ReadModelMaterials(string text, string modelName)
        {
            List<FbxMaterial> materials = new List<FbxMaterial>();

            // The mesh model name still carries its FBX namespace ("Model::"),
            // while the connection lines spell the bare name.
            string bareName = modelName.StartsWith("Model::")
                ? modelName.Substring("Model::".Length)
                : modelName;

            Regex connect = new Regex(
                @"Connect:\s*""OO""\s*,\s*""Material::(?<name>[^""]*)""\s*," +
                @"\s*""Model::(?<model>[^""]*)""",
                RegexOptions.Compiled);

            foreach (Match match in connect.Matches(text))
            {
                if (match.Groups["model"].Value == bareName)
                {
                    materials.Add(ReadMaterial(text, match.Groups["name"].Value));
                }
            }

            return materials;
        }

        static FbxMaterial ReadMaterial(string text, string name)
        {
            FbxMaterial material = new FbxMaterial { Name = name };

            Regex header = new Regex(
                @"Material:\s*""Material::" + Regex.Escape(name) +
                @""",\s*""[^""]*""\s*(?=\{)");

            Match match = header.Match(text);

            if (!match.Success)
            {
                return material;
            }

            string body = ExtractBlock(text, match.Index + match.Length);

            if (body == null)
            {
                return material;
            }

            material.Diffuse = ReadColorProperty(body, "Diffuse",
                                                 new Vector3(1, 1, 1));
            material.Specular = ReadColorProperty(body, "Specular",
                                                  new Vector3(0, 0, 0));
            material.Emissive = ReadColorProperty(body, "Emissive",
                                                  new Vector3(0, 0, 0));
            material.SpecularPower = ReadNumberProperty(body, "Shininess", 18f);

            return material;
        }

        static Vector3 ReadColorProperty(string body, string name,
                                         Vector3 fallback)
        {
            Match match = Regex.Match(body,
                @"Property:\s*""" + name + @""",\s*""Color"",\s*""[^""]*"",\s*" +
                @"(-?[\d.eE+-]+)\s*,\s*(-?[\d.eE+-]+)\s*,\s*(-?[\d.eE+-]+)");

            if (!match.Success)
            {
                return fallback;
            }

            return new Vector3
            {
                X = ParseFloat(match.Groups[1].Value),
                Y = ParseFloat(match.Groups[2].Value),
                Z = ParseFloat(match.Groups[3].Value),
            };
        }

        static float ReadNumberProperty(string body, string name, float fallback)
        {
            Match match = Regex.Match(body,
                @"Property:\s*""" + name + @""",\s*""Number"",\s*""[^""]*"",\s*" +
                @"(-?[\d.eE+-]+)");

            return match.Success ? ParseFloat(match.Groups[1].Value) : fallback;
        }

        static int[] ReadIntArrayOrEmpty(string body, string name)
        {
            Regex start = new Regex($@"(?m)^\s*{Regex.Escape(name)}:\s*(.*)$");

            return start.IsMatch(body)
                ? ReadIntArray(body, name)
                : new int[0];
        }

        // -----------------------------------------------------------------------
        // Geometry conversion
        // -----------------------------------------------------------------------

        class MeshLayer
        {
            public string Mapping;     // ByPolygonVertex, ByVertice, ByPolygon
            public string Reference;   // Direct, IndexToDirect
            public float[] Data;
            public int[] Indices;
        }

        /// <summary>
        /// Appends one geometry to the combined output buffers.
        /// </summary>
        static void AddGeometry(string body, string modelName, string fileText,
                                string textureFile, Vector3 translation,
                                Vector3 rotation, Vector3 scaling,
                                List<float> outPositions, List<float> outNormals,
                                List<float> outUvs, List<int[]> outFaces,
                                List<int> outFaceMaterials,
                                List<FbxMaterial> outMaterials)
        {
            float[] vertices = ReadFloatArray(body, "Vertices");
            int[] polygonIndices = ReadIntArray(body, "PolygonVertexIndex");

            MeshLayer normalLayer = ReadLayer(body, "LayerElementNormal",
                                              "Normals", "NormalsIndex");
            MeshLayer uvLayer = ReadLayer(body, "LayerElementUV", "UV", "UVIndex");

            // Per-polygon material and texture assignment. The art pipeline
            // left the cockpit and engine materials untinted by the atlas, so
            // the polygons carry a -1 texture id even though the model itself
            // has a texture; those parts keep their flat diffuse colour.
            int[] materialIds = ReadIntArrayOrEmpty(body, "Materials");
            int[] textureIds = ReadIntArrayOrEmpty(body, "TextureId");
            List<FbxMaterial> sourceMaterials = ReadModelMaterials(fileText,
                                                                   modelName);

            Dictionary<int, int> materialSlots = new Dictionary<int, int>();

            Matrix transform = Matrix.Create(translation, rotation, scaling);

            int globalCorner = 0;
            int polygonIndex = 0;
            List<int> face = new List<int>();

            for (int i = 0; i <= polygonIndices.Length; i++)
            {
                bool endOfPolygon = i == polygonIndices.Length;

                if (!endOfPolygon)
                {
                    int index = polygonIndices[i];

                    // FBX marks the last vertex of each polygon as -(index + 1).
                    endOfPolygon = index < 0;

                    if (endOfPolygon)
                    {
                        index = -index - 1;
                    }

                    face.Add(index);
                }

                if (endOfPolygon && face.Count > 0)
                {
                    // Emit one split vertex per corner, then fan triangulate.
                    int[] cornerVertex = new int[face.Count];

                    for (int c = 0; c < face.Count; c++)
                    {
                        cornerVertex[c] = EmitCorner(face[c], globalCorner + c,
                                                     vertices, normalLayer,
                                                     uvLayer, transform,
                                                     outPositions, outNormals,
                                                     outUvs);
                    }

                    // Resolve the .x material for this polygon: the source
                    // material, textured only when LayerElementTexture gives
                    // the polygon a texture id.
                    int materialIndex = polygonIndex < materialIds.Length
                        ? materialIds[polygonIndex]
                        : 0;
                    bool textured = textureFile != null &&
                        (textureIds.Length == 0 ||
                         (polygonIndex < textureIds.Length &&
                          textureIds[polygonIndex] >= 0));

                    int faceMaterial = MaterialSlot(materialIndex, textured,
                                                    sourceMaterials,
                                                    textureFile, materialSlots,
                                                    outMaterials);

                    for (int c = 1; c < face.Count - 1; c++)
                    {
                        outFaces.Add(new[]
                        {
                            cornerVertex[0], cornerVertex[c], cornerVertex[c + 1],
                        });
                        outFaceMaterials.Add(faceMaterial);
                    }

                    globalCorner += face.Count;
                    polygonIndex++;
                    face.Clear();
                }
            }
        }

        /// <summary>
        /// Maps one (source material, textured?) pair onto a slot in the .x
        /// material list, adding the material the first time it is seen.
        /// </summary>
        static int MaterialSlot(int sourceIndex, bool textured,
                                List<FbxMaterial> sourceMaterials,
                                string textureFile,
                                Dictionary<int, int> slots,
                                List<FbxMaterial> outMaterials)
        {
            bool hasTexture = textured && textureFile != null;
            int key = sourceIndex * 2 + (hasTexture ? 1 : 0);

            if (slots.TryGetValue(key, out int existing))
            {
                return existing;
            }

            FbxMaterial source =
                sourceIndex >= 0 && sourceIndex < sourceMaterials.Count
                    ? sourceMaterials[sourceIndex]
                    : new FbxMaterial { Name = "material" + sourceIndex };

            outMaterials.Add(new FbxMaterial
            {
                Name = source.Name,
                Diffuse = source.Diffuse,
                Specular = source.Specular,
                Emissive = source.Emissive,
                SpecularPower = source.SpecularPower,
                TextureFile = hasTexture ? textureFile : null,
            });

            int slot = outMaterials.Count - 1;
            slots[key] = slot;

            return slot;
        }

        static int EmitCorner(int vertexIndex, int corner, float[] vertices,
                              MeshLayer normalLayer, MeshLayer uvLayer,
                              Matrix transform, List<float> outPositions,
                              List<float> outNormals, List<float> outUvs)
        {
            // Position.
            Vector3 position = new Vector3
            {
                X = vertices[vertexIndex * 3],
                Y = vertices[vertexIndex * 3 + 1],
                Z = vertices[vertexIndex * 3 + 2],
            };
            position = transform.Apply(position);

            outPositions.Add(position.X);
            outPositions.Add(position.Y);
            outPositions.Add(position.Z);

            // Normal.
            float nx = 0, ny = 0, nz = 1;

            if (normalLayer != null && normalLayer.Data != null &&
                normalLayer.Data.Length >= 3)
            {
                int normalIndex = ResolveIndex(normalLayer, corner, vertexIndex);

                nx = normalLayer.Data[normalIndex * 3];
                ny = normalLayer.Data[normalIndex * 3 + 1];
                nz = normalLayer.Data[normalIndex * 3 + 2];
            }

            outNormals.Add(nx);
            outNormals.Add(ny);
            outNormals.Add(nz);

            // Texture coordinates.
            float u = 0, v = 0;

            if (uvLayer != null && uvLayer.Data != null &&
                uvLayer.Data.Length >= 2)
            {
                int uvIndex = ResolveIndex(uvLayer, corner, vertexIndex);

                u = uvLayer.Data[uvIndex * 2];
                v = uvLayer.Data[uvIndex * 2 + 1];

                // The renderer samples the atlas with V growing down from the
                // top row, the opposite of the bottom-up UV space Maya wrote
                // into the FBX, so flip V once here. Skipping the flip puts
                // every hull's atlas upside down on the model.
                v = 1.0f - v;
            }

            outUvs.Add(u);
            outUvs.Add(v);

            return outPositions.Count / 3 - 1;
        }

        /// <summary>
        /// Resolves the data index for a corner according to the layer's
        /// mapping and reference modes.
        /// </summary>
        static int ResolveIndex(MeshLayer layer, int corner, int vertexIndex)
        {
            if (layer.Mapping == "ByVertice" || layer.Mapping == "ByVertex")
            {
                return vertexIndex;
            }

            // ByPolygonVertex (or ByPolygon as a best effort).
            if (layer.Reference == "IndexToDirect" && layer.Indices != null)
            {
                return layer.Indices[corner];
            }

            return corner;
        }

        // -----------------------------------------------------------------------
        // 3x3 + translation matrix (row vector convention: v' = v * M)
        // -----------------------------------------------------------------------

        class Matrix
        {
            public float M11, M12, M13, M21, M22, M23, M31, M32, M33;
            public float TX, TY, TZ;

            public static Matrix Create(Vector3 translation, Vector3 rotation,
                                        Vector3 scaling)
            {
                // XYZ rotation order: apply scale, then Rx, Ry, Rz, then
                // translation.
                Matrix scale = Diagonal(scaling.X, scaling.Y, scaling.Z);
                Matrix rx = AxisX(rotation.X * MathF.PI / 180f);
                Matrix ry = AxisY(rotation.Y * MathF.PI / 180f);
                Matrix rz = AxisZ(rotation.Z * MathF.PI / 180f);
                Matrix t = Translation(translation.X, translation.Y, translation.Z);

                return Multiply(Multiply(Multiply(Multiply(scale, rx), ry), rz), t);
            }

            static Matrix Diagonal(float x, float y, float z) =>
                new Matrix { M11 = x, M22 = y, M33 = z };

            static Matrix Translation(float x, float y, float z) =>
                new Matrix { M11 = 1, M22 = 1, M33 = 1, TX = x, TY = y, TZ = z };

            static Matrix AxisX(float a)
            {
                float c = MathF.Cos(a), s = MathF.Sin(a);
                return new Matrix { M11 = 1, M22 = c, M23 = s, M32 = -s, M33 = c };
            }

            static Matrix AxisY(float a)
            {
                float c = MathF.Cos(a), s = MathF.Sin(a);
                return new Matrix { M11 = c, M13 = -s, M22 = 1, M31 = s, M33 = c };
            }

            static Matrix AxisZ(float a)
            {
                float c = MathF.Cos(a), s = MathF.Sin(a);
                return new Matrix { M11 = c, M12 = s, M21 = -s, M22 = 1, M33 = 1 };
            }

            public static Matrix Multiply(Matrix a, Matrix b)
            {
                return new Matrix
                {
                    M11 = a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31,
                    M12 = a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32,
                    M13 = a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33,
                    M21 = a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31,
                    M22 = a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32,
                    M23 = a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33,
                    M31 = a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31,
                    M32 = a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32,
                    M33 = a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33,
                    TX = a.TX * b.M11 + a.TY * b.M21 + a.TZ * b.M31 + b.TX,
                    TY = a.TX * b.M12 + a.TY * b.M22 + a.TZ * b.M32 + b.TY,
                    TZ = a.TX * b.M13 + a.TY * b.M23 + a.TZ * b.M33 + b.TZ,
                };
            }

            public Vector3 Apply(Vector3 v) =>
                new Vector3
                {
                    X = M11 * v.X + M12 * v.Y + M13 * v.Z + TX,
                    Y = M21 * v.X + M22 * v.Y + M23 * v.Z + TY,
                    Z = M31 * v.X + M32 * v.Y + M33 * v.Z + TZ,
                };
        }

        // -----------------------------------------------------------------------
        // .x output
        // -----------------------------------------------------------------------

        static string BuildXFile(List<float> positions, List<float> normals,
                                 List<float> uvs, List<int[]> faces,
                                 List<int> faceMaterials,
                                 List<FbxMaterial> materials)
        {
            StringBuilder x = new StringBuilder();

            x.AppendLine("xof 0303txt 0032");

            AppendTemplates(x);

            x.AppendLine("Header {");
            x.AppendLine("\t1; //Major version");
            x.AppendLine("\t0; //Minor version");
            x.AppendLine("\t1; //Flags");
            x.AppendLine("}");

            x.AppendLine("Mesh ConvertedMesh {");
            x.AppendLine($"\t{positions.Count / 3};\t//{positions.Count / 3} vertices");

            for (int i = 0; i < positions.Count; i += 3)
            {
                x.AppendLine($"\t{F(positions[i])};{F(positions[i + 1])};{F(positions[i + 2])};,");
            }

            x.AppendLine($"\t{faces.Count};\t//{faces.Count} faces");

            for (int i = 0; i < faces.Count; i++)
            {
                int[] face = faces[i];
                x.AppendLine($"\t3;{face[0]},{face[1]},{face[2]};;");
            }

            // One material per source material, with the per-face indices the
            // FBX carried so the atlas-textured body, the flat-coloured cockpit
            // and the flat-coloured engines stay separate parts.
            x.AppendLine("\tMeshMaterialList {");
            x.AppendLine($"\t\t{materials.Count};");
            x.AppendLine($"\t\t{faces.Count};");
            x.Append("\t\t");

            for (int i = 0; i < faceMaterials.Count; i++)
            {
                if (i > 0)
                {
                    x.Append(',');
                }

                x.Append(faceMaterials[i]);
            }

            x.AppendLine(";;");

            for (int i = 0; i < materials.Count; i++)
            {
                FbxMaterial material = materials[i];

                x.AppendLine($"\t\tMaterial Material{i} {{");
                x.AppendLine($"\t\t\t{F(material.Diffuse.X)};" +
                             $"{F(material.Diffuse.Y)};" +
                             $"{F(material.Diffuse.Z)};1.000000;;");
                x.AppendLine($"\t\t\t{F(material.SpecularPower)};");
                x.AppendLine($"\t\t\t{F(material.Specular.X)};" +
                             $"{F(material.Specular.Y)};" +
                             $"{F(material.Specular.Z)};;");
                x.AppendLine($"\t\t\t{F(material.Emissive.X)};" +
                             $"{F(material.Emissive.Y)};" +
                             $"{F(material.Emissive.Z)};;");

                if (material.TextureFile != null)
                {
                    x.AppendLine("\t\t\tTextureFilename {");
                    x.AppendLine($"\t\t\t\t\"{material.TextureFile}\";");
                    x.AppendLine("\t\t\t}");
                }

                x.AppendLine("\t\t}");
            }
            x.AppendLine("\t}");

            // Normals, indexed exactly like the vertices.
            x.AppendLine("\tMeshNormals {");
            x.AppendLine($"\t\t{normals.Count / 3};");

            for (int i = 0; i < normals.Count; i += 3)
            {
                x.AppendLine($"\t\t{F(normals[i])};{F(normals[i + 1])};{F(normals[i + 2])};,");
            }

            x.AppendLine($"\t\t{faces.Count};");

            for (int i = 0; i < faces.Count; i++)
            {
                int[] face = faces[i];
                x.AppendLine($"\t3;{face[0]},{face[1]},{face[2]};;");
            }

            x.AppendLine("\t}");

            // Texture coordinates, one per vertex.
            x.AppendLine("\tMeshTextureCoords {");
            x.AppendLine($"\t\t{uvs.Count / 2};");

            for (int i = 0; i < uvs.Count; i += 2)
            {
                x.AppendLine($"\t\t{F(uvs[i])};{F(uvs[i + 1])};,");
            }

            x.AppendLine("\t}");
            x.AppendLine("}");

            return x.ToString();
        }

        static void AppendTemplates(StringBuilder x)
        {
            x.AppendLine(@"template Vector {
 <3D82AB5E-62DA-11cf-AB39-0020AF71E433>
 FLOAT x;
 FLOAT y;
 FLOAT z;
}

template MeshFace {
 <3D82AB5F-62DA-11cf-AB39-0020AF71E433>
 DWORD nFaceVertexIndices;
 array DWORD faceVertexIndices[nFaceVertexIndices];
}

template Mesh {
 <3D82AB44-62DA-11cf-AB39-0020AF71E433>
 DWORD nVertices;
 array Vector vertices[nVertices];
 DWORD nFaces;
 array MeshFace faces[nFaces];
 [...]
}

template Coords2d {
 <F6F23F44-7686-11cf-8F52-0040333594A3>
 FLOAT u;
 FLOAT v;
}

template MeshTextureCoords {
 <F6F23F40-7686-11cf-8F52-0040333594A3>
 DWORD nTextureCoords;
 array Coords2d textureCoords[nTextureCoords];
}

template MeshNormals {
 <F6F23F43-7686-11cf-8F52-0040333594A3>
 DWORD nNormals;
 array Vector normals[nNormals];
 DWORD nFaceNormals;
 array MeshFace faceNormals[nFaceNormals];
}

template TextureFilename {
 <A42790E1-7810-11cf-8F52-0040333594A3>
 STRING filename;
}

template Material {
 <3D82AB4D-62DA-11cf-AB39-0020AF71E433>
 ColorRGBA faceColor;
 FLOAT power;
 ColorRGB specularColor;
 ColorRGB emissiveColor;
 [...]
}

template MeshMaterialList {
 <F6F23F42-7686-11cf-8F52-0040333594A3>
 DWORD nMaterials;
 DWORD nFaceIndexes;
 array DWORD faceIndexes[nFaceIndexes];
 [Material]
}

template ColorRGB {
 <D3E16E81-7838-11cf-8F52-0040333594A3>
 FLOAT red;
 FLOAT green;
 FLOAT blue;
}

template ColorRGBA {
 <35FF44E1-6C7C-11cf-8F52-0040333594A3>
 FLOAT red;
 FLOAT green;
 FLOAT blue;
 FLOAT alpha;
}");
        }

        static string F(float value)
        {
            return value.ToString("0.000000",
                                  System.Globalization.CultureInfo.InvariantCulture);
        }

        // -----------------------------------------------------------------------
        // FBX array parsing (FBX 6.0 inline form: "Name: v,v,v,..." spanning
        // lines, terminated by a blank line or a non numeric line)
        // -----------------------------------------------------------------------

        static float[] ReadFloatArray(string body, string name)
        {
            return ParseFloatList(ReadArrayText(body, name));
        }

        static int[] ReadIntArray(string body, string name)
        {
            return ParseIntList(ReadArrayText(body, name));
        }

        static string ReadArrayText(string body, string name)
        {
            Regex start = new Regex(
                $@"(?m)^\s*{Regex.Escape(name)}:\s*(.*)$",
                RegexOptions.Compiled);

            Match match = start.Match(body);

            if (!match.Success)
            {
                throw new InvalidDataException($"Missing {name} array.");
            }

            StringBuilder text = new StringBuilder();
            text.Append(match.Groups[1].Value);

            int position = body.IndexOf('\n', match.Index + match.Length);

            if (position >= 0)
            {
                // Skip past the first line's newline.
                position += 1;
            }

            while (position >= 0 && position < body.Length)
            {
                int end = body.IndexOf('\n', position);
                string line = (end < 0
                    ? body.Substring(position)
                    : body.Substring(position, end - position)).Trim();

                if (line.Length == 0 || !IsNumericLine(line))
                {
                    break;
                }

                text.Append(',');
                text.Append(line);

                position = end < 0 ? -1 : end + 1;
            }

            return text.ToString();
        }

        static bool IsNumericLine(string line)
        {
            // A continuation line of an FBX array only holds numbers,
            // separators and exponent characters.
            return Regex.IsMatch(line, @"^[\d.eE+,+\s-]*$");
        }

        /// <summary>
        /// Reads one attribute layer (normals or UVs) including its mapping
        /// and reference information.
        /// </summary>
        static MeshLayer ReadLayer(string body, string layerName,
                                   string dataName, string indexName)
        {
            int layerIndex = body.IndexOf(layerName, StringComparison.Ordinal);

            if (layerIndex < 0)
            {
                return null;
            }

            // The layer ends at the next "LayerElement" or the end of the body.
            int nextLayer = body.IndexOf("LayerElement", layerIndex + 1,
                                         StringComparison.Ordinal);

            string slice = nextLayer > 0
                ? body.Substring(layerIndex, nextLayer - layerIndex)
                : body.Substring(layerIndex);

            MeshLayer layer = new MeshLayer
            {
                Mapping = ReadValue(slice, "MappingInformationType"),
                Reference = ReadValue(slice, "ReferenceInformationType"),
            };

            layer.Data = ParseFloatListSafe(ReadArrayTextSafe(slice, dataName));
            layer.Indices = ParseIntListSafe(ReadArrayTextSafe(slice, indexName));

            return layer;
        }

        static string ReadArrayTextSafe(string body, string name)
        {
            try
            {
                return ReadArrayText(body, name);
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }

        static float[] ParseFloatListSafe(string text)
        {
            return text == null ? null : ParseFloatList(text);
        }

        static int[] ParseIntListSafe(string text)
        {
            return text == null ? null : ParseIntList(text);
        }

        static string ReadValue(string body, string name)
        {
            Match match = Regex.Match(body, $@"{name}:\s+""([^""]*)""");
            return match.Success ? match.Groups[1].Value : null;
        }

        static float[] ParseFloatList(string text)
        {
            string[] tokens = text.Split(new[] { ',', '\n', '\r', ' ', '\t' },
                                         StringSplitOptions.RemoveEmptyEntries);

            float[] result = new float[tokens.Length];

            for (int i = 0; i < tokens.Length; i++)
            {
                result[i] = float.Parse(tokens[i],
                                        System.Globalization.NumberStyles.Float,
                                        System.Globalization.CultureInfo.InvariantCulture);
            }

            return result;
        }

        static int[] ParseIntList(string text)
        {
            string[] tokens = text.Split(new[] { ',', '\n', '\r', ' ', '\t' },
                                         StringSplitOptions.RemoveEmptyEntries);

            int[] result = new int[tokens.Length];

            for (int i = 0; i < tokens.Length; i++)
            {
                result[i] = int.Parse(tokens[i],
                                      System.Globalization.CultureInfo.InvariantCulture);
            }

            return result;
        }
    }
}
