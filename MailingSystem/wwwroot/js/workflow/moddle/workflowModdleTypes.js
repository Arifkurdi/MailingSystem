import descriptor from "./moddle.json";

export const workflowModdleExtensions = { [descriptor.prefix]: descriptor };

const qualifiedType = (name) => `${descriptor.prefix}:${name}`;

export const PROCESS_SETTINGS = qualifiedType("ProcessSettings");
export const END_EVENT_SETTINGS = qualifiedType("EndEventSettings");
export const USER_TASK_SETTINGS = qualifiedType("UserTaskSettings");
export const SERVICE_TASK_SETTINGS = qualifiedType("ServiceTaskSettings");
export const VARIABLE = qualifiedType("Variable");
