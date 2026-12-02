import { createPropertyEntry } from "../entries/PropertyEntry";
import { supportsDefault } from "../../validation/conditions";
import { displayName, label } from "../utils/propertyHelpers";
import { group, identityEntries } from "./IdentityGroup";

export function GatewayGroup(element) {
  const businessObject = element.businessObject;
  const entries = identityEntries("gateway", businessObject, label("Gateway ID", "معرّف البوابة"), label("Name", "الاسم"));
  if (supportsDefault(businessObject)) {
    const choices = (businessObject.outgoing ?? [])
      .filter((flow) => flow === businessObject.default || !flow.conditionExpression)
      .map((flow) => ({
        value: flow.id,
        label: flow.name || flow.targetRef?.name || displayName(flow),
      }));
    entries.push(createPropertyEntry("gateway-default-flow", label("Default flow", "المسار الافتراضي"), {
      type: "select", choices,
      description: label("Only outgoing flows without conditions can become the default.", "يمكن تعيين المسارات الصادرة دون شروط كمسار افتراضي."),
      read: () => businessObject.default?.id,
      write: (id, { modeling }) => modeling.updateProperties(element, {
        default: businessObject.outgoing?.find((flow) => flow.id === id),
      }),
    }));
  }
  return group("workflow-gateway", label("Gateway", "البوابة"), entries, true);
}
