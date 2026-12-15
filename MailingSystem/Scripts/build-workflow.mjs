import { build } from "esbuild";

await build({
  entryPoints: {
    "workflow-designer": "wwwroot/js/workflow-designer.js",
    "workflow-tracking": "wwwroot/js/workflow/workflow-tracking.js",
  },
  bundle: true,
  outdir: "wwwroot/dist",
  format: "iife",
  platform: "browser",
  loader: {
    ".woff": "file",
    ".woff2": "file",
    ".ttf": "file",
    ".eot": "file", // Fix: BPMN icon font
    ".svg": "file",
  },
  assetNames: "assets/[name]-[hash]",
});
