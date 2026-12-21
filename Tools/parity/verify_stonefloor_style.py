#!/usr/bin/env python3
"""Guard the WebPreview stone-floor appearance choices in the Unity renderer."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


browser = read("WebPreview/index.html")
unity = read("Assets/Scripts/Gameplay/StoneFloorRenderer.cs")
controller = read("Assets/Scripts/Gameplay/GameController.cs")
shader = read("Assets/Shaders/ProjectColor.shader")

checks = {
    "browser defaults to stone and exposes both floor styles":
        "let floorStyle='stone'" in browser
        and 'id="fs_stone"' in browser and 'id="fs_bw"' in browser,
    "browser black-and-white floor uses black faces, white outlines and white ore":
        "poly(top,'#000','#fff')" in browser
        and "poly(q,'#000','#fff')" in browser
        and "nuggets((u,v)=>P(x+.15+u*.7" in browser,
    "Unity exposes the same two floor style choices":
        'new[] { "TiltedKnight stone", "Black & white" }' in controller
        and "stoneFloor.SetBlackAndWhite(blackAndWhiteFloor)" in controller,
    "Unity black-and-white floor uses the vertex-colour projection shader":
        'Shader.Find("TiltedKnight/ProjectColor")' in unity
        and "o.color=v.color*_Color" in shader and "return i.color" in shader,
    "Unity black-and-white ground cells are black with white face borders":
        "AddSolidQuad(vertices, uvs, colors, triangles, top0, top1, top2, top3, Color.black)" in unity
        and "AddFaceBorder(vertices, uvs, colors, triangles, top0, top1, top2, top3" in unity,
    "Unity computes projected one-pixel stroke width perpendicular to each edge":
        "rig.ProjectWorldToScreen(midpoint + inward * probe, 0f)" in unity
        and "Mathf.Abs(edge.x * offsetInScreen.y - edge.y * offsetInScreen.x)" in unity
        and "float edgeLength = edge.magnitude;" in unity
        and "float halfWidth = Mathf.Clamp(1f / pixelsPerWorld" in unity,
    "Unity black-and-white exposed pit walls preserve black fills and white outlines":
        "AddSolidQuad(vertices, uvs, colors, triangles, p0, p1, p2, p3, Color.black)" in unity
        and "AddFaceBorder(vertices, uvs, colors, triangles, p0, p1, p2, p3" in unity,
    "Unity black-and-white mode keeps the browser's ore flecks on top and pit walls":
        "AddTopNuggets(vertices, uvs, colors, triangles" in unity
        and "AddSideNuggets(vertices, uvs, colors, triangles" in unity,
    "Changing floor style refreshes the mesh without changing the world state":
        "bool styleChanged = lastBlackAndWhite != blackAndWhite;" in unity
        and "coverChanged || styleChanged || moved" in unity
        and "public void SetBlackAndWhite(bool enabled)" in unity,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
print(f"\n{len(checks) - len(failed)}/{len(checks)} floor-style parity checks passed.")
raise SystemExit(1 if failed else 0)
