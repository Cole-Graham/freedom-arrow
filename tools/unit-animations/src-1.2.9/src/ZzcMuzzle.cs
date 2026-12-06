using System;
using System.Collections.Generic;
using UnityEngine;

namespace FAUnitAnimations;

internal static class ZzcMuzzle
{
    private sealed class Frame
    {
        internal Transform Owner;
        internal Renderer Renderer;
        internal MeshFilter Filter;
        internal Mesh Mesh;
        internal Vector3 Tip;
        internal int RetryFrame;
    }

    private static readonly Dictionary<(int owner, int weapon), Frame> Cache = new();
    private static int nextSweep;

    internal static bool Supports(int id) => id is 2009045 or 2009053 or 2010323 or 2010331 or 2019882
        or 2011219 or 2011227 or 2011245 or 2011253 or 2018748 or 2018753 or 2014643;

    private static bool Active(Renderer part) =>
        part && part.enabled && !part.forceRenderingOff && part.gameObject.activeInHierarchy;

    private static bool ReadTip(string name, int id, out Vector3 tip)
    {
        tip = default;
        if (name == null || !name.StartsWith("FAM_m_", StringComparison.Ordinal) ||
            !name.Contains("_faa_", StringComparison.OrdinalIgnoreCase)) return false;
        if (id == 2014643 && name.StartsWith("FAM_m_zsl92a_",StringComparison.Ordinal) &&
            name.Contains("FAG|root/body/turret_0/weapon_0|") && name.Contains("|weapon_0_"))
        {
            tip = new(-.0030f, 2.7416f, 1.21327f);
            return true;
        }
        if (id == 2018753 && name.StartsWith("FAM_m_plz05_",StringComparison.Ordinal) &&
            name.Contains("FAG|root/body/turret_0/turret_0_0/weapon_0|") && name.Contains("|weapon_0_"))
        {
            tip = new(-.9985f, 3.3599f, name.Contains("_l1_") || name.Contains("_l2_") ? -1.53528f : -1.53460f);
            return true;
        }
        if (id == 2018748 && name.StartsWith("FAM_m_plz05_",StringComparison.Ordinal) &&
            name.Contains("FAG|root/body/turret_0/") && name.Contains("|recoil_0_"))
        {
            tip = new(-.020f, 2.033f, 5.038f);
            return true;
        }
        if (id is 2018748 or 2018753 or 2014643 || !name.Contains(".fam_FAG|root/body/turret_0/weapon_0_1_2|")) return false;
        bool coax = id is 2009053 or 2010331 or 2011227 or 2011253;
        if (!name.Contains(coax ? "|weapon_0_1_2_" : "|recoil_0_0_")) return false;
        bool lod2 = name.Contains("_l2_faa_");
        bool lod1 = name.Contains("_l1_faa_");
        // The cumulative publisher merge can append a geometry revision to this family.
        name=name.Replace("_rev.fam_",".fam_",StringComparison.Ordinal);
        if (id is 2009045 or 2009053 or 2011219 or 2011227)
        {
            if (id is 2009045 or 2009053 && name.Contains("_faa_77c26e110b3f.fam_"))
                tip = coax ? new(-.2677f, 2.2889f, lod2 ? .01094f : .0891f) : new(-.0626f, 2.2887f, 1.7334f);
            else if (name.Contains("_faa_d49ee67858d1.fam_") || name.Contains("_faa_8c966f58c232.fam_"))
                tip = coax ? new(-.3243f, 2.3324f, -.0716f) : new(-.0890f, 2.3502f, lod2 ? 1.4089f : 1.4326f);
            else return false;
        }
        else if (id is 2010323 or 2010331 or 2011245 or 2011253)
        {
            if (!name.Contains("_faa_cb0fbbbc7d66.fam_") && !name.Contains("_faa_49e280bc9482.fam_")) return false;
            tip = coax ? new(-.2314f, 2.9123f, lod2 ? .4821f : .4804f) : new(0, 2.5545f, 1.9714f);
        }
        else
        {
            if (id != 2019882 || !name.Contains("_faa_feac66d6fea3.fam_")) return false;
            bool battle = name.Contains("_lo_static_");
            tip = new(0, battle ? 1.3738f : 1.37115f, lod1 || lod2 ? 1.8666f : 1.8657f);
        }
        return true;
    }

    internal static bool TryGet(Transform owner, int weaponId, out Vector3 position, out Quaternion rotation)
        => TryGetFrame(owner, weaponId, out position, out rotation, out _);

    internal static bool TryGetFrame(Transform owner, int weaponId, out Vector3 position, out Quaternion rotation, out Transform frame)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;
        frame = null;
        if (!owner || !Supports(weaponId)) return false;
        var key = (owner.GetInstanceID(), weaponId);
        Cache.TryGetValue(key, out var found);
        if (found != null && found.Owner == owner && ReferenceEquals(found.Renderer, null) && Time.frameCount < found.RetryFrame) return false;
        if (found?.Owner != owner || !Active(found.Renderer) || !found.Filter ||
            found.Filter.sharedMesh != found.Mesh || !found.Renderer.transform.IsChildOf(owner) ||
            (!found.Renderer.isVisible && Time.frameCount >= found.RetryFrame))
        {
            if (Time.frameCount >= nextSweep)
            {
                var gone = new List<(int, int)>();
                foreach (var item in Cache)
                    if (!item.Value.Owner || !item.Value.Renderer) gone.Add(item.Key);
                foreach (var dead in gone) Cache.Remove(dead);
                nextSweep = Time.frameCount + 180;
            }
            Frame fallback = null;
            int best = -1;
            foreach (var filter in owner.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !ReadTip(mesh.name, weaponId, out var tip)) continue;
                var part = filter.GetComponent<Renderer>();
                if (!Active(part)) continue;
                int rank = part.isVisible ? 2 : 1;
                if (rank <= best) continue;
                best = rank;
                fallback = new Frame { Owner = owner, Renderer = part, Filter = filter, Mesh = mesh, Tip = tip, RetryFrame = Time.frameCount + 4 };
                if (rank == 2) break;
            }
            if (fallback == null)
            {
                // A camera cut may stream the matching mesh on the very next frame.
                Cache[key] = new Frame { Owner = owner, RetryFrame = Time.frameCount + 1 };
                return false;
            }
            found = Cache[key] = fallback;
        }
        frame = found.Renderer.transform;
        position = frame.TransformPoint(found.Tip);
        rotation = Quaternion.LookRotation(frame.TransformVector(Vector3.forward), frame.TransformVector(Vector3.up));
        return true;
    }
}
