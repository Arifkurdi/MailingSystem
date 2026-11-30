import { build } from "esbuild";

await build({
  entryPoints: ["wwwroot/js/workflow-designer.js"],
  bundle: true,
  outfile: "wwwroot/dist/workflow-designer.js",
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
