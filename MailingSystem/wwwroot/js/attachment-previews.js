const assetRoot = new URL("../vendor/pdfjs/", import.meta.url);
const numberFormat = new Intl.NumberFormat(document.documentElement.lang);
// Keep unusually large pages within browser canvas limits.
const maxCanvasPixels = 16_777_216;
const maxCanvasSide = 8192;
let pdfLibrary;

function loadViewer() {
  pdfLibrary ??= import(new URL("pdf.min.mjs", assetRoot)).then((pdf) => {
    pdf.GlobalWorkerOptions.workerSrc = new URL("pdf.worker.min.mjs", assetRoot).href;
    return pdf;
  });
  return pdfLibrary;
}

async function showPdf(container) {
  const viewport = container.querySelector(".mail-attachment-pdf-page");
  const canvas = viewport.querySelector("canvas");
  const status = container.querySelector("[data-pdf-status]");
  const pager = container.querySelector("[data-pdf-pagination]");
  const pageStatus = container.querySelector("[data-pdf-page-status]");
  const previous = container.querySelector("[data-pdf-prev]");
  const next = container.querySelector("[data-pdf-next]");
  let activePage = 1;
  let pdfDocument;
  let loadingTask;
  let annotationMode;
  let rendering = false;
  let renderedWidth = 0;
  let renderedPixelRatio = 0;
  const sizeObserver = new ResizeObserver(refreshResolution);
  let resolutionQuery;

  function refreshResolution() {
    const width = viewport.clientWidth;
    const pixelRatio = window.devicePixelRatio || 1;
    if (!rendering && width > 0 && (width !== renderedWidth || pixelRatio !== renderedPixelRatio))
      void render(activePage);
  }

  function watchPixelRatio() {
    resolutionQuery = matchMedia(`(resolution: ${window.devicePixelRatio || 1}dppx)`);
    resolutionQuery.addEventListener("change", onPixelRatioChange, { once: true });
  }

  function onPixelRatioChange() {
    watchPixelRatio();
    refreshResolution();
  }

  function showError() {
    sizeObserver.disconnect();
    window.removeEventListener("resize", refreshResolution);
    resolutionQuery?.removeEventListener("change", onPixelRatioChange);
    canvas.hidden = true;
    pager.hidden = true;
    status.textContent = container.dataset.pdfUnavailable;
    status.hidden = false;
    void loadingTask?.destroy().catch(() => {});
  }

  async function render(pageNumber) {
    rendering = true;
    previous.disabled = next.disabled = true;
    container.setAttribute("aria-busy", "true");
    const newPage = pageNumber !== activePage;
    try {
      const page = await pdfDocument.getPage(pageNumber);
      const original = page.getViewport({ scale: 1 });
      const width = Math.max(1, viewport.clientWidth);
      const pixelRatio = window.devicePixelRatio || 1;
      const pageViewport = page.getViewport({ scale: width / original.width });
      const outputScale = Math.min(
        pixelRatio,
        Math.sqrt(maxCanvasPixels / (pageViewport.width * pageViewport.height)),
        maxCanvasSide / Math.max(pageViewport.width, pageViewport.height),
      );

      canvas.style.inlineSize = `${pageViewport.width}px`;
      canvas.width = Math.max(1, Math.floor(pageViewport.width * outputScale));
      canvas.height = Math.max(1, Math.floor(pageViewport.height * outputScale));
      await page.render({
        canvas,
        viewport: pageViewport,
        transform: [canvas.width / pageViewport.width, 0, 0, canvas.height / pageViewport.height, 0, 0],
        annotationMode,
      }).promise;
      page.cleanup();
      renderedWidth = width;
      renderedPixelRatio = pixelRatio;
      activePage = pageNumber;
      pageStatus.textContent = container.dataset.pdfPage
        .replace("{0}", numberFormat.format(activePage))
        .replace("{1}", numberFormat.format(pdfDocument.numPages));
      previous.disabled = activePage === 1;
      next.disabled = activePage === pdfDocument.numPages;
      status.hidden = true;
      canvas.hidden = false;
      pager.hidden = pdfDocument.numPages <= 1;
      if (newPage) viewport.scrollTop = 0;
    } catch {
      showError();
      return false;
    } finally {
      rendering = false;
      container.removeAttribute("aria-busy");
    }
    // The window can resize again while PDF.js is drawing.
    refreshResolution();
    return true;
  }

  try {
    const pdf = await loadViewer();
    annotationMode = pdf.AnnotationMode.DISABLE;
    loadingTask = pdf.getDocument({
      url: container.dataset.pdfUrl,
      cMapUrl: new URL("cmaps/", assetRoot).href,
      standardFontDataUrl: new URL("standard_fonts/", assetRoot).href,
      iccUrl: new URL("iccs/", assetRoot).href,
      wasmUrl: new URL("wasm/", assetRoot).href,
      maxImageSize: 40_000_000,
      enableXfa: false,
    });
    pdfDocument = await loadingTask.promise;

    previous.addEventListener("click", () => void render(activePage - 1));
    next.addEventListener("click", () => void render(activePage + 1));
    if (await render(activePage)) {
      sizeObserver.observe(viewport);
      window.addEventListener("resize", refreshResolution);
      watchPixelRatio();
    }
  } catch {
    showError();
  }
}

const observer = new IntersectionObserver((entries) => {
  for (const entry of entries) {
    if (!entry.isIntersecting) continue;
    observer.unobserve(entry.target);
    void showPdf(entry.target);
  }
}, { rootMargin: "250px" });

for (const preview of document.querySelectorAll("[data-pdf-url]")) observer.observe(preview);
