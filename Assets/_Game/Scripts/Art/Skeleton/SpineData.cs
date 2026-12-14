using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlab.Art
{
    public enum BoneTransformMode
    {
        Normal,
        NoRotationOrReflection
    }

    public enum SpineAttachmentType
    {
        Region,
        Mesh
    }

    public enum SpineCurveType
    {
        Linear,
        Stepped,
        Bezier
    }

    public struct SpineCurve
    {
        public SpineCurveType type;
        public float cx1, cy1, cx2, cy2;
    }

    public struct SpineRotateKey
    {
        public float time;
        public float angle;
        public SpineCurve curve;
    }

    public struct SpineVec2Key
    {
        public float time;
        public float x;
        public float y;
        public SpineCurve curve;
    }

    public struct SpineAttachmentKey
    {
        public float time;
        public string name;
    }

    public struct SpineDrawOrderOffset
    {
        public int slotIndex;
        public int offset;
    }

    public struct SpineDrawOrderKey
    {
        public float time;
        public SpineDrawOrderOffset[] offsets;
    }

    public sealed class SpineBoneTimeline
    {
        public int boneIndex;
        public SpineRotateKey[] rotate;
        public SpineVec2Key[] translate;
        public SpineVec2Key[] scale;
        public SpineVec2Key[] shear;
    }

    public sealed class SpineSlotTimeline
    {
        public int slotIndex;
        public SpineAttachmentKey[] attachments;
    }

    public sealed class SpineAnimationData
    {
        public string name;
        public float duration;
        public SpineBoneTimeline[] boneTimelines;
        public SpineSlotTimeline[] slotTimelines;
        public SpineDrawOrderKey[] drawOrderKeys;
    }

    public sealed class SpineBoneData
    {
        public int index;
        public int parentIndex;
        public string name;
        public float length;
        public float x, y;
        public float rotation;
        public float scaleX = 1f, scaleY = 1f;
        public float shearX, shearY;
        public BoneTransformMode inherit;
    }

    public sealed class SpineSlotData
    {
        public int index;
        public int boneIndex;
        public string name;
        public string defaultAttachment;
    }

    public struct SpineBoneWeight
    {
        public int boneIndex;
        public float x, y;
        public float weight;
    }

    public sealed class SpineAttachmentData
    {
        public string name;
        public string path;
        public SpineAttachmentType type;

        // Region
        public float x, y;
        public float rotation;
        public float scaleX = 1f, scaleY = 1f;
        public float width, height;

        // Mesh
        public int vertexCount;
        public float[] uvs;
        public int[] triangles;
        public bool isWeighted;
        public float[] unweightedXY;
        public int[] weightStarts;
        public int[] weightCounts;
        public SpineBoneWeight[] weights;
    }

    public sealed class SpineIkData
    {
        public string name;
        public int order;
        public int parentBoneIndex;
        public int childBoneIndex;
        public int targetBoneIndex;
        public bool bendPositive = true;
        public float mix = 1f;
    }

    public sealed class SpineTransformConstraintData
    {
        public string name;
        public int order;
        public int[] boneIndices;
        public int targetBoneIndex;
        public float rotation;
        public float x, y;
        public float rotateMix = 1f;
        public float translateMix = 1f;
        public float scaleMix = 1f;
        public float shearMix = 1f;
    }

    /// <summary>
    /// Dữ liệu skeleton đọc từ file Spine 3.8 JSON (không phụ thuộc package ngoài).
    /// Khớp 1:1 định dạng và quy ước toán với Tools/spine_bake.py.
    /// </summary>
    public sealed class SpineSkeletonData
    {
        public float x, y, width, height;
        public SpineBoneData[] bones;
        public SpineSlotData[] slots;
        public SpineIkData[] ikConstraints;
        public SpineTransformConstraintData[] transformConstraints;
        public Dictionary<string, int> boneIndexByName;
        public Dictionary<string, int> slotIndexByName;
        public Dictionary<string, SpineAttachmentData>[] slotSkins;
        public Dictionary<string, SpineAnimationData> animations;

        public int FindBoneIndex(string name) =>
            name != null && boneIndexByName.TryGetValue(name, out int idx) ? idx : -1;

        public int FindSlotIndex(string name) =>
            name != null && slotIndexByName.TryGetValue(name, out int idx) ? idx : -1;

        public SpineAttachmentData GetAttachment(int slotIndex, string attachmentName)
        {
            if (attachmentName == null || slotIndex < 0 || slotIndex >= slotSkins.Length) return null;
            var map = slotSkins[slotIndex];
            return map != null && map.TryGetValue(attachmentName, out var att) ? att : null;
        }

        public static SpineSkeletonData Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
                throw new ArgumentException("JSON skeleton rỗng.", nameof(json));

            var root = MiniJson.Parse(json) as Dictionary<string, object>;
            if (root == null)
                throw new FormatException("File JSON skeleton không phải JSON object hợp lệ.");

            var data = new SpineSkeletonData();

            if (TryGetDict(root, "skeleton", out var skelInfo))
            {
                data.x = GetFloat(skelInfo, "x", 0f);
                data.y = GetFloat(skelInfo, "y", 0f);
                data.width = GetFloat(skelInfo, "width", 0f);
                data.height = GetFloat(skelInfo, "height", 0f);
            }

            // 1. Bones
            var boneList = GetList(root, "bones");
            data.bones = new SpineBoneData[boneList.Count];
            data.boneIndexByName = new Dictionary<string, int>(boneList.Count, StringComparer.Ordinal);
            for (int i = 0; i < boneList.Count; i++)
            {
                var bd = (Dictionary<string, object>)boneList[i];
                string bname = GetString(bd, "name");
                string pname = GetString(bd, "parent");
                int parentIdx = pname != null && data.boneIndexByName.TryGetValue(pname, out int pi) ? pi : -1;
                string transformStr = GetString(bd, "transform", "normal");

                var bone = new SpineBoneData
                {
                    index = i,
                    parentIndex = parentIdx,
                    name = bname,
                    length = GetFloat(bd, "length", 0f),
                    x = GetFloat(bd, "x", 0f),
                    y = GetFloat(bd, "y", 0f),
                    rotation = GetFloat(bd, "rotation", 0f),
                    scaleX = GetFloat(bd, "scaleX", 1f),
                    scaleY = GetFloat(bd, "scaleY", 1f),
                    shearX = GetFloat(bd, "shearX", 0f),
                    shearY = GetFloat(bd, "shearY", 0f),
                    inherit = string.Equals(transformStr, "noRotationOrReflection", StringComparison.Ordinal)
                        ? BoneTransformMode.NoRotationOrReflection
                        : BoneTransformMode.Normal
                };
                data.bones[i] = bone;
                data.boneIndexByName[bname] = i;
            }

            // 2. Slots
            var slotList = GetList(root, "slots");
            data.slots = new SpineSlotData[slotList.Count];
            data.slotIndexByName = new Dictionary<string, int>(slotList.Count, StringComparer.Ordinal);
            data.slotSkins = new Dictionary<string, SpineAttachmentData>[slotList.Count];
            for (int i = 0; i < slotList.Count; i++)
            {
                var sd = (Dictionary<string, object>)slotList[i];
                string sname = GetString(sd, "name");
                string bname = GetString(sd, "bone");
                data.slots[i] = new SpineSlotData
                {
                    index = i,
                    boneIndex = data.FindBoneIndex(bname),
                    name = sname,
                    defaultAttachment = GetString(sd, "attachment")
                };
                data.slotIndexByName[sname] = i;
            }

            // 3. Skins (hỗ trợ cả Spine 3.8 dạng mảng lẫn 3.7 dạng dict)
            Dictionary<string, object> skinAttachments = null;
            if (root.TryGetValue("skins", out var skinsObj))
            {
                if (skinsObj is List<object> skinArr && skinArr.Count > 0)
                {
                    var firstSkin = skinArr[0] as Dictionary<string, object>;
                    if (firstSkin != null) TryGetDict(firstSkin, "attachments", out skinAttachments);
                }
                else if (skinsObj is Dictionary<string, object> skinDict)
                {
                    if (TryGetDict(skinDict, "default", out var defSkin))
                        skinAttachments = TryGetDict(defSkin, "attachments", out var inner) ? inner : defSkin;
                }
            }

            if (skinAttachments != null)
            {
                foreach (var kvSlot in skinAttachments)
                {
                    int slotIdx = data.FindSlotIndex(kvSlot.Key);
                    if (slotIdx < 0) continue;
                    var attMapObj = kvSlot.Value as Dictionary<string, object>;
                    if (attMapObj == null) continue;

                    var map = new Dictionary<string, SpineAttachmentData>(attMapObj.Count, StringComparer.Ordinal);
                    foreach (var kvAtt in attMapObj)
                    {
                        var ad = kvAtt.Value as Dictionary<string, object>;
                        if (ad == null) continue;
                        map[kvAtt.Key] = ParseAttachment(kvAtt.Key, ad);
                    }
                    data.slotSkins[slotIdx] = map;
                }
            }

            // 4. IK constraints (sắp xếp theo order)
            var ikList = GetList(root, "ik");
            var iks = new List<SpineIkData>(ikList.Count);
            for (int i = 0; i < ikList.Count; i++)
            {
                var cd = (Dictionary<string, object>)ikList[i];
                var cBones = GetList(cd, "bones");
                if (cBones.Count < 2) continue;
                iks.Add(new SpineIkData
                {
                    name = GetString(cd, "name"),
                    order = GetInt(cd, "order", 0),
                    parentBoneIndex = data.FindBoneIndex(cBones[0] as string),
                    childBoneIndex = data.FindBoneIndex(cBones[1] as string),
                    targetBoneIndex = data.FindBoneIndex(GetString(cd, "target")),
                    bendPositive = GetBool(cd, "bendPositive", true),
                    mix = GetFloat(cd, "mix", 1f)
                });
            }
            iks.Sort((a, b) => a.order.CompareTo(b.order));
            data.ikConstraints = iks.ToArray();

            // 5. Transform constraints (sắp xếp theo order)
            var tcList = GetList(root, "transform");
            var tcs = new List<SpineTransformConstraintData>(tcList.Count);
            for (int i = 0; i < tcList.Count; i++)
            {
                var cd = (Dictionary<string, object>)tcList[i];
                var cBones = GetList(cd, "bones");
                var bIndices = new int[cBones.Count];
                for (int j = 0; j < cBones.Count; j++)
                    bIndices[j] = data.FindBoneIndex(cBones[j] as string);

                tcs.Add(new SpineTransformConstraintData
                {
                    name = GetString(cd, "name"),
                    order = GetInt(cd, "order", 0),
                    boneIndices = bIndices,
                    targetBoneIndex = data.FindBoneIndex(GetString(cd, "target")),
                    rotation = GetFloat(cd, "rotation", 0f),
                    x = GetFloat(cd, "x", 0f),
                    y = GetFloat(cd, "y", 0f),
                    rotateMix = GetFloat(cd, "rotateMix", 1f),
                    translateMix = GetFloat(cd, "translateMix", 1f),
                    scaleMix = GetFloat(cd, "scaleMix", 1f),
                    shearMix = GetFloat(cd, "shearMix", 1f)
                });
            }
            tcs.Sort((a, b) => a.order.CompareTo(b.order));
            data.transformConstraints = tcs.ToArray();

            // 6. Animations
            data.animations = new Dictionary<string, SpineAnimationData>(StringComparer.Ordinal);
            if (TryGetDict(root, "animations", out var animsDict))
            {
                foreach (var kv in animsDict)
                {
                    if (kv.Value is Dictionary<string, object> ad)
                        data.animations[kv.Key] = ParseAnimation(kv.Key, ad, data);
                }
            }

            return data;
        }

        private static SpineAttachmentData ParseAttachment(string name, Dictionary<string, object> ad)
        {
            string typeStr = GetString(ad, "type", "region");
            var att = new SpineAttachmentData
            {
                name = name,
                path = GetString(ad, "path", name),
                type = string.Equals(typeStr, "mesh", StringComparison.Ordinal)
                    ? SpineAttachmentType.Mesh
                    : SpineAttachmentType.Region,
                width = GetFloat(ad, "width", 0f),
                height = GetFloat(ad, "height", 0f)
            };

            if (att.type == SpineAttachmentType.Region)
            {
                att.x = GetFloat(ad, "x", 0f);
                att.y = GetFloat(ad, "y", 0f);
                att.rotation = GetFloat(ad, "rotation", 0f);
                att.scaleX = GetFloat(ad, "scaleX", 1f);
                att.scaleY = GetFloat(ad, "scaleY", 1f);
            }
            else
            {
                att.uvs = GetFloatArray(ad, "uvs");
                att.triangles = GetIntArray(ad, "triangles");
                var rawVerts = GetFloatArray(ad, "vertices");
                att.vertexCount = att.uvs.Length / 2;

                if (rawVerts.Length == att.uvs.Length)
                {
                    att.isWeighted = false;
                    att.unweightedXY = rawVerts;
                }
                else
                {
                    // Định dạng weighted mesh của Spine: [count, boneIdx, x, y, weight, ...]
                    // Giải nén sẵn thành mảng phẳng lúc load để biến dạng mỗi frame không phát sinh GC.
                    att.isWeighted = true;
                    att.weightStarts = new int[att.vertexCount];
                    att.weightCounts = new int[att.vertexCount];
                    var wList = new List<SpineBoneWeight>(att.vertexCount * 2);

                    int cursor = 0;
                    int vIdx = 0;
                    while (cursor < rawVerts.Length && vIdx < att.vertexCount)
                    {
                        int cnt = (int)rawVerts[cursor++];
                        att.weightStarts[vIdx] = wList.Count;
                        att.weightCounts[vIdx] = cnt;
                        for (int k = 0; k < cnt; k++)
                        {
                            wList.Add(new SpineBoneWeight
                            {
                                boneIndex = (int)rawVerts[cursor],
                                x = rawVerts[cursor + 1],
                                y = rawVerts[cursor + 2],
                                weight = rawVerts[cursor + 3]
                            });
                            cursor += 4;
                        }
                        vIdx++;
                    }
                    att.weights = wList.ToArray();
                }
            }

            return att;
        }

        private static SpineAnimationData ParseAnimation(string name, Dictionary<string, object> ad, SpineSkeletonData skel)
        {
            float maxTime = 0f;

            // Bone timelines
            var boneTls = new List<SpineBoneTimeline>();
            if (TryGetDict(ad, "bones", out var bonesDict))
            {
                foreach (var kv in bonesDict)
                {
                    int bIdx = skel.FindBoneIndex(kv.Key);
                    if (bIdx < 0 || !(kv.Value is Dictionary<string, object> tlDict)) continue;

                    var btl = new SpineBoneTimeline { boneIndex = bIdx };
                    if (tlDict.TryGetValue("rotate", out var rObj) && rObj is List<object> rList)
                    {
                        btl.rotate = new SpineRotateKey[rList.Count];
                        for (int i = 0; i < rList.Count; i++)
                        {
                            var kd = (Dictionary<string, object>)rList[i];
                            float t = GetFloat(kd, "time", 0f);
                            if (t > maxTime) maxTime = t;
                            btl.rotate[i] = new SpineRotateKey
                            {
                                time = t,
                                angle = GetFloat(kd, "angle", 0f),
                                curve = ParseCurve(kd)
                            };
                        }
                    }

                    btl.translate = ParseVec2Timeline(tlDict, "translate", 0f, 0f, ref maxTime);
                    btl.scale = ParseVec2Timeline(tlDict, "scale", 1f, 1f, ref maxTime);
                    btl.shear = ParseVec2Timeline(tlDict, "shear", 0f, 0f, ref maxTime);
                    boneTls.Add(btl);
                }
            }

            // Slot attachment timelines
            var slotTls = new List<SpineSlotTimeline>();
            if (TryGetDict(ad, "slots", out var slotsDict))
            {
                foreach (var kv in slotsDict)
                {
                    int sIdx = skel.FindSlotIndex(kv.Key);
                    if (sIdx < 0 || !(kv.Value is Dictionary<string, object> tlDict)) continue;
                    if (!tlDict.TryGetValue("attachment", out var aObj) || !(aObj is List<object> aList)) continue;

                    var keys = new SpineAttachmentKey[aList.Count];
                    for (int i = 0; i < aList.Count; i++)
                    {
                        var kd = (Dictionary<string, object>)aList[i];
                        float t = GetFloat(kd, "time", 0f);
                        if (t > maxTime) maxTime = t;
                        keys[i] = new SpineAttachmentKey
                        {
                            time = t,
                            name = GetString(kd, "name")
                        };
                    }
                    slotTls.Add(new SpineSlotTimeline { slotIndex = sIdx, attachments = keys });
                }
            }

            // DrawOrder timeline
            SpineDrawOrderKey[] drawOrderKeys = null;
            if (ad.TryGetValue("drawOrder", out var doObj) && doObj is List<object> doList && doList.Count > 0)
            {
                drawOrderKeys = new SpineDrawOrderKey[doList.Count];
                for (int i = 0; i < doList.Count; i++)
                {
                    var kd = (Dictionary<string, object>)doList[i];
                    float t = GetFloat(kd, "time", 0f);
                    if (t > maxTime) maxTime = t;

                    SpineDrawOrderOffset[] offsets = null;
                    if (kd.TryGetValue("offsets", out var offObj) && offObj is List<object> offList)
                    {
                        var list = new List<SpineDrawOrderOffset>(offList.Count);
                        for (int j = 0; j < offList.Count; j++)
                        {
                            var od = (Dictionary<string, object>)offList[j];
                            int sIdx = skel.FindSlotIndex(GetString(od, "slot"));
                            if (sIdx >= 0)
                            {
                                list.Add(new SpineDrawOrderOffset
                                {
                                    slotIndex = sIdx,
                                    offset = GetInt(od, "offset", 0)
                                });
                            }
                        }
                        offsets = list.ToArray();
                    }

                    drawOrderKeys[i] = new SpineDrawOrderKey { time = t, offsets = offsets };
                }
            }

            return new SpineAnimationData
            {
                name = name,
                duration = maxTime > 0f ? maxTime : 1f,
                boneTimelines = boneTls.ToArray(),
                slotTimelines = slotTls.ToArray(),
                drawOrderKeys = drawOrderKeys
            };
        }

        private static SpineVec2Key[] ParseVec2Timeline(
            Dictionary<string, object> tlDict, string key, float defX, float defY, ref float maxTime)
        {
            if (!tlDict.TryGetValue(key, out var obj) || !(obj is List<object> list)) return null;
            var res = new SpineVec2Key[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var kd = (Dictionary<string, object>)list[i];
                float t = GetFloat(kd, "time", 0f);
                if (t > maxTime) maxTime = t;
                res[i] = new SpineVec2Key
                {
                    time = t,
                    x = GetFloat(kd, "x", defX),
                    y = GetFloat(kd, "y", defY),
                    curve = ParseCurve(kd)
                };
            }
            return res;
        }

        private static SpineCurve ParseCurve(Dictionary<string, object> kd)
        {
            if (!kd.TryGetValue("curve", out var cObj) || cObj == null)
                return new SpineCurve { type = SpineCurveType.Linear };

            if (cObj is string s && string.Equals(s, "stepped", StringComparison.Ordinal))
                return new SpineCurve { type = SpineCurveType.Stepped };

            if (cObj is double d)
            {
                return new SpineCurve
                {
                    type = SpineCurveType.Bezier,
                    cx1 = (float)d,
                    cy1 = GetFloat(kd, "c2", 0f),
                    cx2 = GetFloat(kd, "c3", 1f),
                    cy2 = GetFloat(kd, "c4", 1f)
                };
            }

            return new SpineCurve { type = SpineCurveType.Linear };
        }

        // ---- Helpers đọc JSON dict ----
        private static bool TryGetDict(Dictionary<string, object> d, string key, out Dictionary<string, object> val)
        {
            if (d.TryGetValue(key, out var obj) && obj is Dictionary<string, object> dict)
            {
                val = dict;
                return true;
            }
            val = null;
            return false;
        }

        private static List<object> GetList(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var obj) && obj is List<object> list ? list : EmptyList;

        private static readonly List<object> EmptyList = new List<object>(0);

        private static string GetString(Dictionary<string, object> d, string key, string def = null) =>
            d.TryGetValue(key, out var obj) && obj is string s ? s : def;

        private static float GetFloat(Dictionary<string, object> d, string key, float def) =>
            d.TryGetValue(key, out var obj) && obj is double v ? (float)v : def;

        private static int GetInt(Dictionary<string, object> d, string key, int def) =>
            d.TryGetValue(key, out var obj) && obj is double v ? (int)Math.Round(v) : def;

        private static bool GetBool(Dictionary<string, object> d, string key, bool def) =>
            d.TryGetValue(key, out var obj) && obj is bool b ? b : def;

        private static float[] GetFloatArray(Dictionary<string, object> d, string key)
        {
            var list = GetList(d, key);
            var arr = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = list[i] is double v ? (float)v : 0f;
            return arr;
        }

        private static int[] GetIntArray(Dictionary<string, object> d, string key)
        {
            var list = GetList(d, key);
            var arr = new int[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = list[i] is double v ? (int)Math.Round(v) : 0;
            return arr;
        }

        // ---- Parser JSON gọn nhẹ tự viết (không cần Newtonsoft / MiniJSON ngoài) ----
        private sealed class MiniJson
        {
            private readonly string text;
            private readonly int len;
            private int pos;
            private readonly StringBuilder sb = new StringBuilder(64);

            private MiniJson(string text)
            {
                this.text = text;
                this.len = text.Length;
            }

            public static object Parse(string json)
            {
                var p = new MiniJson(json);
                return p.ReadValue();
            }

            private void SkipWhitespace()
            {
                while (pos < len)
                {
                    char c = text[pos];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') pos++;
                    else break;
                }
            }

            private object ReadValue()
            {
                SkipWhitespace();
                if (pos >= len) return null;
                char c = text[pos];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': pos += 4; return true;
                    case 'f': pos += 5; return false;
                    case 'n': pos += 4; return null;
                    default: return ReadNumber();
                }
            }

            private Dictionary<string, object> ReadObject()
            {
                pos++; // '{'
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWhitespace();
                if (pos < len && text[pos] == '}') { pos++; return dict; }

                while (pos < len)
                {
                    SkipWhitespace();
                    string key = ReadString();
                    SkipWhitespace();
                    if (pos < len && text[pos] == ':') pos++;
                    object val = ReadValue();
                    dict[key] = val;
                    SkipWhitespace();
                    if (pos < len && text[pos] == ',') { pos++; continue; }
                    if (pos < len && text[pos] == '}') { pos++; break; }
                    break;
                }
                return dict;
            }

            private List<object> ReadArray()
            {
                pos++; // '['
                var list = new List<object>();
                SkipWhitespace();
                if (pos < len && text[pos] == ']') { pos++; return list; }

                while (pos < len)
                {
                    list.Add(ReadValue());
                    SkipWhitespace();
                    if (pos < len && text[pos] == ',') { pos++; continue; }
                    if (pos < len && text[pos] == ']') { pos++; break; }
                    break;
                }
                return list;
            }

            private string ReadString()
            {
                pos++; // '"'
                sb.Length = 0;
                while (pos < len)
                {
                    char c = text[pos++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\' && pos < len)
                    {
                        char esc = text[pos++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (pos + 4 <= len)
                                {
                                    string hex = text.Substring(pos, 4);
                                    pos += 4;
                                    if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                        sb.Append((char)code);
                                }
                                break;
                            default: sb.Append(esc); break;
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            private double ReadNumber()
            {
                int start = pos;
                while (pos < len)
                {
                    char c = text[pos];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                        pos++;
                    else
                        break;
                }
                string token = text.Substring(start, pos - start);
                return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) ? val : 0.0;
            }
        }
    }
}
