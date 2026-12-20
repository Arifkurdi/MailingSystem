import { label } from "./properties/utils/propertyHelpers.js";

async function request(url, method = "GET", body, signal, token) {
  const headers = { Accept: "application/json" };
  if (method !== "GET") {
    token ??= document.querySelector('input[name="__RequestVerificationToken"]')?.value;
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
export const postTaskCommand = (url, body, token) => request(url, "POST", body, undefined, token);

function withId(url, id) {
  return url.replace("00000000-0000-0000-0000-000000000000", encodeURIComponent(id));
}

function directoryUrl(url, { query, departmentId, roleId }) {
  const result = new URL(url, document.baseURI);
  if (query) result.searchParams.set("q", query);
  if (departmentId) result.searchParams.set("departmentId", departmentId);
  if (roleId) result.searchParams.set("roleId", roleId);
  return result;
}

export function getDepartmentRoles(url, departmentId, signal) {
  return request(withId(url, departmentId), "GET", undefined, signal);
}

export function getAssignee(url, id, filters = {}, signal) {
  return request(directoryUrl(withId(url, id), filters), "GET", undefined, signal);
}

export function searchAssignees(url, { signal, ...filters } = {}) {
  return request(directoryUrl(url, filters), "GET", undefined, signal);
}

export function searchDelegationCandidates(url, query, signal) {
  return request(directoryUrl(url, { query }), "GET", undefined, signal);
}
