using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlab.Art
{
    /// <summary>
    /// Bản chụp pose local của 1 xương (dùng để trộn tư thế mượt khi đổi anim mà không cấp phát GC).
    /// </summary>
    public struct BoneLocalPose
    {
        public float x, y;
        public float rotation;
        public float scaleX, scaleY;
        public float shearX, shearY;
    }

    /// <summary>
    /// Trạng thái runtime của 1 xương (local pose + ma trận thế giới 2x2 [a,b;c,d] và vị trí [wx,wy]).
    /// Khớp 1:1 hàm Bone.update trong Tools/spine_bake.py.
    /// </summary>
    public sealed class SkeletonBoneState
    {
        public readonly SpineBoneData data;
        public readonly SkeletonBoneState parent;

        // Pose local hiện tại (sau setup / timeline / blend / procedural)
        public float x, y;
        public float rotation;
        public float scaleX, scaleY;
        public float shearX, shearY;

        // Pose local đã áp vào ma trận thế giới (dùng cho IK và refresh xương con)
        public float ax, ay;
        public float arot;
        public float asx, asy;
        public float ashx, ashy;

        // Ma trận affine 2D trong không gian skeleton (đơn vị Spine)
        public float a, b, c, d;
        public float wx, wy;

        public SkeletonBoneState(SpineBoneData data, SkeletonBoneState parent)
        {
            this.data = data;
            this.parent = parent;
            ResetToSetup();
        }

        public void ResetToSetup()
        {
            x = data.x;
            y = data.y;
            rotation = data.rotation;
            scaleX = data.scaleX;
            scaleY = data.scaleY;
            shearX = data.shearX;
            shearY = data.shearY;
        }

        public void UpdateWorldTransform() =>
            UpdateWorldTransform(x, y, rotation, scaleX, scaleY, shearX, shearY);

        public void UpdateWorldTransform(float lx, float ly, float rot, float sx, float sy, float shx, float shy)
        {
            ax = lx; ay = ly; arot = rot; asx = sx; asy = sy; ashx = shx; ashy = shy;

            if (parent == null)
            {
                float rx = (rot + shx) * Mathf.Deg2Rad;
                float ry = (rot + 90f + shy) * Mathf.Deg2Rad;
                a = Mathf.Cos(rx) * sx;
                b = Mathf.Cos(ry) * sy;
                c = Mathf.Sin(rx) * sx;
                d = Mathf.Sin(ry) * sy;
                wx = lx;
                wy = ly;
                return;
            }

            float pa = parent.a, pb = parent.b, pc = parent.c, pd = parent.d;
            wx = pa * lx + pb * ly + parent.wx;
            wy = pc * lx + pd * ly + parent.wy;

            if (data.inherit == BoneTransformMode.NoRotationOrReflection)
            {
                // Xương không thừa hưởng xoay/lật từ cha (vd: bàn chân phải giữ góc theo IK target)
                float q = pa * pa + pc * pc;
                float prx;
                if (q > 0.0001f)
                {
                    q = Mathf.Abs(pa * pd - pb * pc) / q;
                    pb = pc * q;
                    pd = pa * q;
                    prx = Mathf.Atan2(pc, pa) * Mathf.Rad2Deg;
                }
                else
                {
                    pa = 0f;
                    pc = 0f;
                    prx = 90f - Mathf.Atan2(pd, pb) * Mathf.Rad2Deg;
                }

                float rx = (rot + shx - prx) * Mathf.Deg2Rad;
                float ry = (rot + shy - prx + 90f) * Mathf.Deg2Rad;
                float la = Mathf.Cos(rx) * sx, lb = Mathf.Cos(ry) * sy;
                float lc = Mathf.Sin(rx) * sx, ld = Mathf.Sin(ry) * sy;
                a = pa * la - pb * lc;
                b = pa * lb - pb * ld;
                c = pc * la + pd * lc;
                d = pc * lb + pd * ld;
                return;
            }

            {
                float rx = (rot + shx) * Mathf.Deg2Rad;
                float ry = (rot + 90f + shy) * Mathf.Deg2Rad;
                float la = Mathf.Cos(rx) * sx, lb = Mathf.Cos(ry) * sy;
                float lc = Mathf.Sin(rx) * sx, ld = Mathf.Sin(ry) * sy;
                a = pa * la + pb * lc;
                b = pa * lb + pb * ld;
                c = pc * la + pd * lc;
                d = pc * lb + pd * ld;
            }
        }
    }

    /// <summary>
    /// Tư thế runtime của toàn bộ skeleton: đánh giá timeline (rotate/translate/scale/shear/slot/drawOrder),
    /// tính ma trận xương, giải IK 2 xương và Transform Constraint.
    /// Tái sử dụng toàn bộ mảng để không phát sinh GC mỗi frame.
    /// </summary>
    public sealed class SkeletonPose
    {
        public SpineSkeletonData Data { get; }
        public SkeletonBoneState[] Bones { get; }
        public string[] SlotAttachments { get; }
        public int[] DrawOrder { get; }

        private readonly int[][] childBoneIndices;
        private readonly int[] unchangedSlots;

        public SkeletonPose(SpineSkeletonData data)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));

            int boneCount = data.bones.Length;
            Bones = new SkeletonBoneState[boneCount];
            var childLists = new List<int>[boneCount];
            for (int i = 0; i < boneCount; i++)
            {
                childLists[i] = new List<int>();
                var bd = data.bones[i];
                var parent = bd.parentIndex >= 0 ? Bones[bd.parentIndex] : null;
                Bones[i] = new SkeletonBoneState(bd, parent);
                if (bd.parentIndex >= 0) childLists[bd.parentIndex].Add(i);
            }

            childBoneIndices = new int[boneCount][];
            for (int i = 0; i < boneCount; i++)
                childBoneIndices[i] = childLists[i].ToArray();

            int slotCount = data.slots.Length;
            SlotAttachments = new string[slotCount];
            DrawOrder = new int[slotCount];
            unchangedSlots = new int[slotCount];

            ResetToSetupPose();
            UpdateWorldAndConstraints();
        }

        public void ResetToSetupPose()
        {
            for (int i = 0; i < Bones.Length; i++)
                Bones[i].ResetToSetup();

            for (int i = 0; i < Data.slots.Length; i++)
            {
                SlotAttachments[i] = Data.slots[i].defaultAttachment;
                DrawOrder[i] = i;
            }
        }

        /// <summary>
        /// Đánh giá timeline của animation tại thời điểm time vào local pose + slot + drawOrder (chưa giải world/IK).
        /// Tách riêng bước này để Bước 3 (blend 2 pose) và Bước 4 (procedural cộng vào local pose) xen vào trước IK.
        /// </summary>
        public void ApplyAnimationLocal(SpineAnimationData anim, float time)
        {
            ResetToSetupPose();
            if (anim == null) return;

            var btls = anim.boneTimelines;
            if (btls != null)
            {
                for (int i = 0; i < btls.Length; i++)
                {
                    var tl = btls[i];
                    var b = Bones[tl.boneIndex];

                    if (tl.rotate != null && tl.rotate.Length > 0)
                        b.rotation += SampleRotate(tl.rotate, time);

                    if (tl.translate != null && tl.translate.Length > 0)
                    {
                        SampleVec2(tl.translate, time, 0f, 0f, out float dx, out float dy);
                        b.x += dx;
                        b.y += dy;
                    }

                    if (tl.scale != null && tl.scale.Length > 0)
                    {
                        SampleVec2(tl.scale, time, 1f, 1f, out float kx, out float ky);
                        b.scaleX *= kx;
                        b.scaleY *= ky;
                    }

                    if (tl.shear != null && tl.shear.Length > 0)
                    {
                        SampleVec2(tl.shear, time, 0f, 0f, out float shx, out float shy);
                        b.shearX += shx;
                        b.shearY += shy;
                    }
                }
            }

            var stls = anim.slotTimelines;
            if (stls != null)
            {
                for (int i = 0; i < stls.Length; i++)
                {
                    var tl = stls[i];
                    var keys = tl.attachments;
                    if (keys == null || keys.Length == 0) continue;

                    string cur = SlotAttachments[tl.slotIndex];
                    for (int k = 0; k < keys.Length; k++)
                    {
                        if (keys[k].time <= time + 1e-6f) cur = keys[k].name;
                        else break;
                    }
                    SlotAttachments[tl.slotIndex] = cur;
                }
            }

            if (anim.drawOrderKeys != null && anim.drawOrderKeys.Length > 0)
                ApplyDrawOrder(anim.drawOrderKeys, time);
        }

        /// <summary>Sao chép toàn bộ pose local hiện tại sang mảng đệm (không GC).</summary>
        public void CopyLocalPoseTo(BoneLocalPose[] buffer)
        {
            if (buffer == null) return;
            int count = Mathf.Min(Bones.Length, buffer.Length);
            for (int i = 0; i < count; i++)
            {
                var b = Bones[i];
                buffer[i] = new BoneLocalPose
                {
                    x = b.x,
                    y = b.y,
                    rotation = b.rotation,
                    scaleX = b.scaleX,
                    scaleY = b.scaleY,
                    shearX = b.shearX,
                    shearY = b.shearY
                };
            }
        }

        /// <summary>
        /// Nội suy từng xương từ bản chụp fromPose sang pose local hiện tại theo trọng số alpha (0..1).
        /// Góc xoay dùng Mathf.LerpAngle để luôn đi theo cung ngắn nhất (kể cả khi lệch bội số 360 độ).
        /// </summary>
        public void BlendFromLocalPose(BoneLocalPose[] fromPose, float alpha)
        {
            if (fromPose == null) return;
            alpha = Mathf.Clamp01(alpha);
            if (alpha >= 1f) return;

            int count = Mathf.Min(Bones.Length, fromPose.Length);
            for (int i = 0; i < count; i++)
            {
                var b = Bones[i];
                ref readonly var f = ref fromPose[i];
                b.x = Mathf.Lerp(f.x, b.x, alpha);
                b.y = Mathf.Lerp(f.y, b.y, alpha);
                b.rotation = Mathf.LerpAngle(f.rotation, b.rotation, alpha);
                b.scaleX = Mathf.Lerp(f.scaleX, b.scaleX, alpha);
                b.scaleY = Mathf.Lerp(f.scaleY, b.scaleY, alpha);
                b.shearX = Mathf.Lerp(f.shearX, b.shearX, alpha);
                b.shearY = Mathf.Lerp(f.shearY, b.shearY, alpha);
            }
        }

        /// <summary>Tính ma trận thế giới xương rồi giải lần lượt IK và Transform Constraint.</summary>
        public void UpdateWorldAndConstraints()
        {
            UpdateWorldTransforms();

            var iks = Data.ikConstraints;
            if (iks != null)
            {
                for (int i = 0; i < iks.Length; i++)
                    ApplyIk(iks[i]);
            }

            var tcs = Data.transformConstraints;
            if (tcs != null)
            {
                for (int i = 0; i < tcs.Length; i++)
                    ApplyTransformConstraint(tcs[i]);
            }
        }

        /// <summary>Đánh giá trọn gói 1 animation tại thời điểm time (local timeline -> world -> IK -> TC).</summary>
        public void PoseAnimation(SpineAnimationData anim, float time)
        {
            ApplyAnimationLocal(anim, time);
            UpdateWorldAndConstraints();
        }

        public void UpdateWorldTransforms()
        {
            for (int i = 0; i < Bones.Length; i++)
                Bones[i].UpdateWorldTransform();
        }

        public void RefreshChildren(int boneIndex)
        {
            var children = childBoneIndices[boneIndex];
            for (int i = 0; i < children.Length; i++)
            {
                int ci = children[i];
                var b = Bones[ci];
                b.UpdateWorldTransform(b.ax, b.ay, b.arot, b.asx, b.asy, b.ashx, b.ashy);
                RefreshChildren(ci);
            }
        }

        public SkeletonBoneState FindBone(string name)
        {
            int idx = Data.FindBoneIndex(name);
            return idx >= 0 ? Bones[idx] : null;
        }

        // ---- IK 2 xương (khớp 1:1 apply_ik trong Tools/spine_bake.py) ----
        private void ApplyIk(SpineIkData c)
        {
            if (c.parentBoneIndex < 0 || c.childBoneIndex < 0 || c.targetBoneIndex < 0) return;

            var parent = Bones[c.parentBoneIndex];
            var child = Bones[c.childBoneIndex];
            var target = Bones[c.targetBoneIndex];

            float bend = c.bendPositive ? 1f : -1f;
            float mix = c.mix;

            float px = parent.ax, py = parent.ay;
            float cx = child.ax, cy = child.ay;
            float cwx = parent.a * cx + parent.b * cy + parent.wx;
            float cwy = parent.c * cx + parent.d * cy + parent.wy;

            var pp = parent.parent;
            float a = 1f, b = 0f, cc = 0f, d = 1f, ppwx = 0f, ppwy = 0f;
            if (pp != null)
            {
                a = pp.a; b = pp.b; cc = pp.c; d = pp.d;
                ppwx = pp.wx; ppwy = pp.wy;
            }

            float det = a * d - b * cc;
            if (Mathf.Abs(det) < 1e-7f) return;
            float idt = 1f / det;

            float x = cwx - ppwx, y = cwy - ppwy;
            float dx = (x * d - y * b) * idt - px;
            float dy = (y * a - x * cc) * idt - py;
            float l1 = Mathf.Sqrt(dx * dx + dy * dy);
            float l2 = child.data.length * child.asx * parent.asx;
            float denom = 2f * l1 * l2;
            if (Mathf.Abs(denom) < 1e-7f) return;

            x = target.wx - ppwx;
            y = target.wy - ppwy;
            float tx = (x * d - y * b) * idt - px;
            float ty = (y * a - x * cc) * idt - py;
            float dd = tx * tx + ty * ty;

            float cos = Mathf.Clamp((dd - l1 * l1 - l2 * l2) / denom, -1f, 1f);
            float a2 = Mathf.Acos(cos) * bend;
            float aa = l1 + l2 * cos;
            float bb = l2 * Mathf.Sin(a2);
            float a1 = Mathf.Atan2(ty * aa - tx * bb, tx * aa + ty * bb);
            float os = Mathf.Atan2(cy, cx);

            float r1 = Wrap180((a1 - os) * Mathf.Rad2Deg - parent.arot);
            parent.UpdateWorldTransform(px, py, parent.arot + r1 * mix, parent.asx, parent.asy, 0f, 0f);

            float r2 = Wrap180((a2 + os) * Mathf.Rad2Deg - child.ashx - child.arot);
            child.UpdateWorldTransform(cx, cy, child.arot + r2 * mix, child.asx, child.asy, child.ashx, child.ashy);

            // Cập nhật xương con khác của parent (nếu có) và toàn bộ nhánh con của child
            var pChildren = childBoneIndices[c.parentBoneIndex];
            for (int i = 0; i < pChildren.Length; i++)
            {
                int ci = pChildren[i];
                if (ci == c.childBoneIndex) continue;
                var sib = Bones[ci];
                sib.UpdateWorldTransform(sib.ax, sib.ay, sib.arot, sib.asx, sib.asy, sib.ashx, sib.ashy);
                RefreshChildren(ci);
            }
            RefreshChildren(c.childBoneIndex);
        }

        // ---- Transform Constraint (khớp 1:1 apply_tc trong Tools/spine_bake.py) ----
        private void ApplyTransformConstraint(SpineTransformConstraintData c)
        {
            if (c.targetBoneIndex < 0 || c.boneIndices == null) return;

            var target = Bones[c.targetBoneIndex];
            float rmix = c.rotateMix;
            float tmix = c.translateMix;
            float ta = target.a, tc = target.c;
            float refl = (target.a * target.d - target.b * target.c > 0f) ? 1f : -1f;
            float off = c.rotation * Mathf.Deg2Rad * refl;

            for (int i = 0; i < c.boneIndices.Length; i++)
            {
                int bi = c.boneIndices[i];
                if (bi < 0) continue;
                var b = Bones[bi];
                bool modified = false;

                if (rmix != 0f)
                {
                    float r = Mathf.Atan2(tc, ta) - Mathf.Atan2(b.c, b.a) + off;
                    while (r > Mathf.PI) r -= 2f * Mathf.PI;
                    while (r < -Mathf.PI) r += 2f * Mathf.PI;
                    r *= rmix;

                    float co = Mathf.Cos(r), si = Mathf.Sin(r);
                    float ba = b.a, bb = b.b, bc = b.c, bd = b.d;
                    b.a = co * ba - si * bc;
                    b.b = co * bb - si * bd;
                    b.c = si * ba + co * bc;
                    b.d = si * bb + co * bd;
                    modified = true;
                }

                if (tmix != 0f)
                {
                    float tx = target.a * c.x + target.b * c.y + target.wx;
                    float ty = target.c * c.x + target.d * c.y + target.wy;
                    b.wx += (tx - b.wx) * tmix;
                    b.wy += (ty - b.wy) * tmix;
                    modified = true;
                }

                if (modified) RefreshChildren(bi);
            }
        }

        // ---- DrawOrderTimeline của Spine 3.8 (không phát sinh GC) ----
        private void ApplyDrawOrder(SpineDrawOrderKey[] keys, float time)
        {
            int activeIdx = -1;
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i].time <= time + 1e-6f) activeIdx = i;
                else break;
            }

            int n = Data.slots.Length;
            if (activeIdx < 0 || keys[activeIdx].offsets == null || keys[activeIdx].offsets.Length == 0)
            {
                for (int i = 0; i < n; i++) DrawOrder[i] = i;
                return;
            }

            var offsets = keys[activeIdx].offsets;
            for (int i = 0; i < n; i++) DrawOrder[i] = -1;

            int unchangedCount = 0;
            int orig = 0;
            for (int k = 0; k < offsets.Length; k++)
            {
                int slotIdx = offsets[k].slotIndex;
                while (orig < slotIdx && orig < n)
                    unchangedSlots[unchangedCount++] = orig++;
                if (orig < n)
                {
                    int dst = Mathf.Clamp(orig + offsets[k].offset, 0, n - 1);
                    DrawOrder[dst] = orig;
                    orig++;
                }
            }
            while (orig < n)
                unchangedSlots[unchangedCount++] = orig++;

            for (int i = n - 1; i >= 0; i--)
            {
                if (DrawOrder[i] < 0 && unchangedCount > 0)
                    DrawOrder[i] = unchangedSlots[--unchangedCount];
            }
        }

        // ---- Nội suy keyframe & đường cong Bezier (khớp spine_bake.py) ----
        private static float SampleRotate(SpineRotateKey[] keys, float time)
        {
            int count = keys.Length;
            if (time <= keys[0].time) return keys[0].angle;
            for (int i = 0; i < count - 1; i++)
            {
                float ta = keys[i].time;
                float tb = keys[i + 1].time;
                if (time < tb)
                {
                    float p = tb > ta ? (time - ta) / (tb - ta) : 0f;
                    p = EvaluateCurve(in keys[i].curve, p);
                    return keys[i].angle + (keys[i + 1].angle - keys[i].angle) * p;
                }
            }
            return keys[count - 1].angle;
        }

        private static void SampleVec2(
            SpineVec2Key[] keys, float time, float defX, float defY, out float rx, out float ry)
        {
            int count = keys.Length;
            if (count == 0) { rx = defX; ry = defY; return; }
            if (time <= keys[0].time) { rx = keys[0].x; ry = keys[0].y; return; }

            for (int i = 0; i < count - 1; i++)
            {
                float ta = keys[i].time;
                float tb = keys[i + 1].time;
                if (time < tb)
                {
                    float p = tb > ta ? (time - ta) / (tb - ta) : 0f;
                    p = EvaluateCurve(in keys[i].curve, p);
                    rx = keys[i].x + (keys[i + 1].x - keys[i].x) * p;
                    ry = keys[i].y + (keys[i + 1].y - keys[i].y) * p;
                    return;
                }
            }

            rx = keys[count - 1].x;
            ry = keys[count - 1].y;
        }

        private static float EvaluateCurve(in SpineCurve c, float p)
        {
            switch (c.type)
            {
                case SpineCurveType.Stepped: return 0f;
                case SpineCurveType.Bezier: return BezierY(c.cx1, c.cy1, c.cx2, c.cy2, p);
                default: return p;
            }
        }

        private static float BezierY(float cx1, float cy1, float cx2, float cy2, float x)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 22; i++)
            {
                float mid = (lo + hi) * 0.5f;
                float inv = 1f - mid;
                float bx = 3f * inv * inv * mid * cx1 + 3f * inv * mid * mid * cx2 + mid * mid * mid;
                if (bx < x) lo = mid;
                else hi = mid;
            }
            float t = (lo + hi) * 0.5f;
            float it = 1f - t;
            return 3f * it * it * t * cy1 + 3f * it * t * t * cy2 + t * t * t;
        }

        private static float Wrap180(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            else if (deg < -180f) deg += 360f;
            return deg;
        }
    }
}
