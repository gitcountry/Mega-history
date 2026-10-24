// ◆ Technical root Support: the occurrence order of two observations from their source coordinates only; Unordered when
//   they cannot be ordered.
using System;

namespace Mega.Support.Observation
{
    public enum OccurrenceOrder { Before, After, Unordered }

    public static class ObservedOrder
    {
        // [Constraint] Before or After only when first and second both have known source coordinates in one clock
        //   domain whose difference exceeds their combined precision, or else valid disjoint source UTC intervals;
        //   otherwise Unordered. Receipt ticks are never used as occurrence time. Order states sequence only, never
        //   cause or expectedness.
        public static OccurrenceOrder Compare(ObservationTime first, ObservationTime second) { throw new NotImplementedException(); }
    }
}
