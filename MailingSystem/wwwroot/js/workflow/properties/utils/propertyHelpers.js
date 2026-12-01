export function label(en, ar) {
  return typeof document !== "undefined" && document.documentElement.lang.startsWith("ar")
    ? ar
    : en;
}

export function options(values) {
  return values.map(([value, en, ar]) => ({ value, label: label(en, ar) }));
}

export function getSettings(owner, type) {
  return owner?.extensionElements?.values?.find((entry) => entry.$type === type);
}

export function createChild(moddle, parent, type, properties = {}) {
  const child = moddle.create(type, properties);
  child.$parent = parent;
  return child;
}

export function updateSettings(services, element, owner, type, properties) {
  const { modeling, moddle } = services;
  const settings = getSettings(owner, type);
  if (settings) {
    modeling.updateModdleProperties(element, settings, properties);
    return;
  }

  const extension = owner.extensionElements;
  const entry = createChild(moddle, extension, type, properties);
  const children = Object.values(properties).filter(Array.isArray).flat();
  for (const child of children) {
    if (child?.$type) child.$parent = entry;
  }
  if (extension) {
    modeling.updateModdleProperties(element, extension, { values: [...extension.get("values"), entry] });
    return;
  }

  const container = createChild(moddle, owner, "bpmn:ExtensionElements", { values: [entry] });
  entry.$parent = container;
  modeling.updateModdleProperties(element, owner, { extensionElements: container });
}

export function updateTogether(commandStack, updates) {
  commandStack.execute("properties-panel.multi-command-executor", updates.map(([element, properties, moddleElement]) => ({
    cmd: moddleElement ? "element.updateModdleProperties" : "element.updateProperties",
    context: { element, properties, moddleElement },
  })));
}

export function workflowProcess(object) {
  if (object?.$type === "bpmn:Participant") return object.processRef;
  for (let current = object; current; current = current.$parent) {
    if (current.$type === "bpmn:Process") return current;
  }
}

export function* processElements(container) {
  for (const element of container.flowElements ?? []) {
    yield element;
    if (element.flowElements) yield* processElements(element);
  }
}

export function displayName(object) {
  return object?.name || object?.id || "";
}

const variableKeys = new WeakMap();
let nextKey = 0;

export function itemKey(item) {
  if (!variableKeys.has(item)) variableKeys.set(item, ++nextKey);
  return variableKeys.get(item);
}
