import { cp, mkdir } from "node:fs/promises";

const source = new URL("../node_modules/pdfjs-dist/", import.meta.url);
const destination = new URL("../wwwroot/vendor/pdfjs/", import.meta.url);

await mkdir(destination, { recursive: true });
for (const file of ["pdf.min.mjs", "pdf.worker.min.mjs"]) {
  await cp(new URL(`build/${file}`, source), new URL(file, destination));
}
for (const directory of ["cmaps", "standard_fonts", "iccs", "wasm"]) {
  await cp(new URL(directory, source), new URL(directory, destination), { recursive: true });
}
await cp(new URL("LICENSE", source), new URL("LICENSE", destination));
