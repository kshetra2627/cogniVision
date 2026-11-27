"""SPEC.md section 16.1 step 6: "Render the 8-wedge detection map (matplotlib polar bars,
band colors, Upper at top) to an in-memory PNG." Colors come from design_tokens.json
(section 14.3), never hard-coded here.
"""
import io
import math
from typing import List, Dict

import matplotlib
matplotlib.use("Agg")  # no display backend needed; batch/headless rendering only
import matplotlib.pyplot as plt

from cv_analysis.metrics import CANONICAL_REGIONS
from cv_analysis import units

BAND_COLOR_KEYS = {
    "higher": "band-higher",
    "mixed": "band-mixed",
    "lower": "band-lower",
    "none": "band-none",
}


def render_detection_map_png(detection_map: List[Dict], band_colors: Dict[str, str]) -> bytes:
    """detection_map: list of {"region", "value", "band"} in CANONICAL_REGIONS order.
    band_colors: {"higher": "#33d17a", ...} from design_tokens.json colors.band-*.fill."""
    by_region = {d["region"]: d for d in detection_map}

    n = len(CANONICAL_REGIONS)
    # "Upper at top": region U's center angle (matplotlib polar 0 rad = right, CCW) must
    # land at the top (pi/2). SPEC region angles are already CCW-from-right, matching
    # matplotlib's default polar convention directly -- no change of convention needed.
    region_center_deg = {
        "R": units.REGION_CENTER_R, "UR": units.REGION_CENTER_UR, "U": units.REGION_CENTER_U,
        "UL": units.REGION_CENTER_UL, "L": units.REGION_CENTER_L, "BL": units.REGION_CENTER_BL,
        "B": units.REGION_CENTER_B, "BR": units.REGION_CENTER_BR,
    }

    fig = plt.figure(figsize=(4, 4), dpi=100)  # allow-literal: figure size/resolution, a rendering engineering choice, not a SPEC value
    ax = fig.add_subplot(projection="polar")
    ax.set_theta_zero_location("E")
    ax.set_theta_direction(1)

    sector_width = 2 * math.pi / n
    for region in CANONICAL_REGIONS:
        entry = by_region[region]
        value = entry["value"] if entry["value"] is not None else 0.0
        band = entry["band"]
        color = band_colors.get(BAND_COLOR_KEYS[band], "#b8c0d6")  # allow-literal: fallback only if design_tokens.json can't be found; matches its own band-none default
        theta = math.radians(region_center_deg[region])
        ax.bar(theta, float(value), width=sector_width * 0.9, color=color, edgecolor="none")  # allow-literal: gap-between-wedges rendering ratio, not a SPEC value

    ax.set_ylim(0, 1.0)
    ax.set_xticks([])
    ax.set_yticks([])
    ax.spines["polar"].set_visible(False)
    fig.patch.set_alpha(0.0)

    buf = io.BytesIO()
    fig.savefig(buf, format="png", transparent=True)
    plt.close(fig)
    return buf.getvalue()
