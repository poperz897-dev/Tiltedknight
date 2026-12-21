// Reads the actual browser P(x,y,z) from WebPreview/index.html and writes
// deterministic cases for the Unity/Mono projection-parity runner.
const { chromium } = require("playwright");
const fs = require("fs");
const path = require("path");

let state = 0x6d2b79f5;
function random() {
  state = (state + 0x6D2B79F5) >>> 0;
  let t = state;
  t = Math.imul(t ^ (t >>> 15), 1 | t);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
}

(async () => {
  const cases = [];
  for (let i = 0; i < 6000; i++) {
    const floorAngle = 20 + random() * 70;
    const wallAngle = 20 + random() * 70;
    const linked = random() < 0.3;
    const baseY = random() < 0.15 ? 0 : -random() * 0.6;
    cases.push({
      focusX: -320 + random() * 640,
      focusZ: -320 + random() * 640,
      distance: 16 + random() * 134,
      fov: 4 + random() * 46,
      floorAngle, wallAngle, linked,
      x: -320 + random() * 640,
      z: -320 + random() * 640,
      baseY,
      worldY: baseY + random() * 12
    });
  }

  const browser = await chromium.launch({ headless: true });
  const page = await browser.newPage({ viewport: { width: 1600, height: 900 }, deviceScaleFactor: 1 });
  await page.goto("http://localhost:8765/index.html");
  await page.waitForFunction(() => typeof P === "function" && typeof setCam === "function" && typeof cam !== "undefined" && typeof LOOK_Z !== "undefined", null, { timeout: 120000 });

  const expected = await page.evaluate((samples) => {
    const out = [];
    for (const c of samples) {
      cam.floor = c.floorAngle;
      cam.wall = c.wallAngle;
      cam.link = c.linked;
      cam.dist = c.distance;
      cam.fov = c.fov;
      pl.x = c.focusX;
      pl.z = c.focusZ - LOOK_Z;
      pan.x = 0;
      pan.z = 0;
      setCam();
      EL = -c.baseY;
      const p = P(c.x, c.worldY - c.baseY, c.z);
      EL = 0;
      out.push([p[0], CH - p[1]]);
    }
    return out;
  }, cases);

  const lines = ["focusX,focusZ,distance,fov,floorAngle,wallAngle,linked,pixelX,pixelY,pixelWidth,pixelHeight,x,worldY,z,groundY,expectedX,expectedY"];
  for (let i = 0; i < cases.length; i++) {
    const c = cases[i];
    lines.push([
      c.focusX,c.focusZ,c.distance,c.fov,c.floorAngle,c.wallAngle,c.linked ? 1 : 0,
      0,0,1600,900,c.x,c.worldY,c.z,c.baseY,expected[i][0],expected[i][1]
    ].join(","));
  }
  fs.writeFileSync(path.join(__dirname, "projection_cases.csv"), lines.join("\n") + "\n");
  console.log("Browser P() projection cases:", cases.length);
  await browser.close();
})().catch(err => { console.error(err); process.exit(1); });
