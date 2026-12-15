import { label } from "../utils/propertyHelpers";
import { group, identityEntries } from "./IdentityGroup";

export function GatewayGroup(element) {
  return group("workflow-gateway", label("Exclusive gateway", "بوابة حصرية"),
    identityEntries("gateway", element.businessObject, label("Gateway ID", "معرّف البوابة"), label("Name", "الاسم")), true);
}
