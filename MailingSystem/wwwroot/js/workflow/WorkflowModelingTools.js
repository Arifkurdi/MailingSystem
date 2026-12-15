import { label } from "./properties/utils/propertyHelpers";

const paletteEntries = new Set([
  "hand-tool", "lasso-tool", "space-tool", "global-connect-tool", "tool-separator",
  "create.start-event", "create.end-event", "create.exclusive-gateway",
]);
const contextEntries = new Set(["append.end-event", "append.gateway", "connect", "replace", "delete"]);
const replacementEntries = new Set([
  "replace-with-none-start", "replace-with-none-end", "replace-with-user-task",
  "replace-with-exclusive-gateway", "replace-with-sequence-flow",
]);

function keep(entries, allowed) {
  return Object.fromEntries(Object.entries(entries).filter(([id]) => allowed.has(id)));
}

class WorkflowModelingTools {
  constructor(palette, contextPad, popupMenu, create, elementFactory, autoPlace) {
    this.create = create;
    this.elementFactory = elementFactory;
    this.autoPlace = autoPlace;
    palette.registerProvider(500, this);
    contextPad.registerProvider(500, this);
    popupMenu.registerProvider("bpmn-replace", 500, this);
  }

  getPaletteEntries() {
    return (entries) => {
      const start = (event) => this.create.start(event, this.createUserTask());
      return {
        ...keep(entries, paletteEntries),
        "create.user-task": {
          group: "activity",
          className: "bpmn-icon-user-task",
          title: label("Create user task", "إنشاء مهمة مستخدم"),
          action: { click: start, dragstart: start },
        },
      };
    };
  }

  getContextPadEntries() {
    return (entries) => {
      const allowed = keep(entries, contextEntries);
      if (entries["append.append-task"]) {
        allowed["append.user-task"] = {
          group: "model",
          className: "bpmn-icon-user-task",
          title: label("Append user task", "إضافة مهمة مستخدم"),
          action: {
            click: (_, source) => this.autoPlace.append(source, this.createUserTask()),
            dragstart: (event, source) => this.create.start(event, this.createUserTask(), { source }),
          },
        };
      }
      return allowed;
    };
  }

  getPopupMenuEntries() {
    return (entries) => keep(entries, replacementEntries);
  }

  getPopupMenuHeaderEntries() {
    return () => ({});
  }

  createUserTask() {
    return this.elementFactory.createShape({ type: "bpmn:UserTask" });
  }
}

WorkflowModelingTools.$inject = ["palette", "contextPad", "popupMenu", "create", "elementFactory", "autoPlace"];

export default {
  __init__: ["workflowModelingTools"],
  workflowModelingTools: ["type", WorkflowModelingTools],
};
