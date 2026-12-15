import { label } from "./properties/utils/propertyHelpers.js";

async function request(url, method = "GET", body, signal) {
  const headers = { Accept: "application/json" };
  if (method !== "GET") {
    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
    if (!token) throw new Error(label("Missing antiforgery token.", "رمز التحقق مفقود."));
    headers.RequestVerificationToken = token;
  }
  if (body !== undefined) headers["Content-Type"] = "application/json";

  const response = await fetch(url, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
    signal,
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    const error = new Error(problem?.detail || problem?.title ||
      label("The workflow request failed.", "تعذر تنفيذ طلب سير العمل."));
    error.status = response.status;
    if (response.status === 400 && problem?.isValid === false && Array.isArray(problem.errors)) {
      error.diagnostics = problem.errors;
    }
    throw error;
  }

  return response.status === 204 ? null : response.json();
}

export const getVersion = (url) => request(url);
export const saveDraft = (url, bpmnXml, version) => request(url, "PUT", { bpmnXml, version });
export const validateWorkflow = (url) => request(url, "POST");
export const publishWorkflow = (url, version) => request(url, "POST", { version });
export const createVersion = (url) => request(url, "POST");
export const setActive = (url, isActive) => request(url, "PATCH", isActive);
export const getOrganizationalUnits = (url) => request(url);
export const getAssignee = (url, id, signal) =>
  request(url.replace("00000000-0000-0000-0000-000000000000", encodeURIComponent(id)), "GET", undefined, signal);

export function searchAssignees(url, query, signal) {
  const searchUrl = new URL(url, document.baseURI);
  searchUrl.searchParams.set("q", query);
  return request(searchUrl, "GET", undefined, signal);
}
