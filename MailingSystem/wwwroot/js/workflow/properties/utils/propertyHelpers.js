export function label(en, ar) {
  return typeof document !== "undefined" && document.documentElement.lang.startsWith("ar")
    ? ar
    : en;
}

export function options(values) {
  return values.map(([value, en, ar]) => ({ value, label: label(en, ar) }));
}

export function getSettings(settingsOwner, settingsType) {
  return settingsOwner?.extensionElements?.values?.find((entry) => entry.$type === settingsType);
}

export function createChild(moddle, parent, type, properties = {}) {
  const child = moddle.create(type, properties);
  child.$parent = parent;
  return child;
}

export function updateSettings(services, element, settingsOwner, settingsType, properties) {
  const { modeling, moddle } = services;
  const settings = getSettings(settingsOwner, settingsType);
  if (settings) {
    modeling.updateModdleProperties(element, settings, properties);
    return;
  }

  const extension = settingsOwner.extensionElements;
  const entry = createChild(moddle, extension, settingsType, properties);
  const children = Object.values(properties).filter(Array.isArray).flat();
  for (const child of children) {
    if (child?.$type) child.$parent = entry;
  }
  if (extension) {
    modeling.updateModdleProperties(element, extension, { values: [...extension.get("values"), entry] });
    return;
  }

  const container = createChild(moddle, settingsOwner, "bpmn:ExtensionElements", { values: [entry] });
  entry.$parent = container;
  modeling.updateModdleProperties(element, settingsOwner, { extensionElements: container });
}

export function executePropertyUpdatesAsOneCommand(commandStack, updates) {
  commandStack.execute("properties-panel.multi-command-executor", updates.map(([element, properties, moddleElement]) => ({
    cmd: moddleElement ? "element.updateModdleProperties" : "element.updateProperties",
    context: { element, properties, moddleElement },
  })));
}

export function findOwningProcess(object) {
  if (object?.$type === "bpmn:Participant") return object.processRef;
  for (let current = object; current; current = current.$parent) {
    if (current.$type === "bpmn:Process") return current;
  }
}

export function* walkProcessFlowElements(container) {
  for (const element of container.flowElements ?? []) {
    yield element;
    if (element.flowElements) yield* walkProcessFlowElements(element);
  }
}

export function displayName(object) {
  return object?.name || object?.id || "";
}

const listItemKeys = new WeakMap();
let nextKey = 0;

export function itemKey(item) {
  if (!listItemKeys.has(item)) listItemKeys.set(item, ++nextKey);
  return listItemKeys.get(item);
}
