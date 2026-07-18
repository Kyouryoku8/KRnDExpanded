using System;
using System.Collections.Generic;

namespace KRnD
{
    /// <summary>All pristine adapter snapshots for a single stock part prefab.</summary>
    public class PartStats
    {
        private readonly Dictionary<string, UpgradeSnapshot> snapshots;

        public PartStats(Part part)
        {
            if (part == null) throw new ArgumentNullException("part");
            snapshots = UpgradeRegistry.Instance.CaptureSnapshots(part);
        }

        public bool TryGetSnapshot(string upgradeId, out UpgradeSnapshot snapshot)
        {
            return snapshots.TryGetValue(UpgradeRegistry.Instance.CanonicalizeId(upgradeId), out snapshot);
        }

        public IEnumerable<string> UpgradeIds { get { return snapshots.Keys; } }
    }
}
