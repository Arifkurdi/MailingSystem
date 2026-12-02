import descriptor from "./moddle.json";

export const workflowModdleExtensions = { [descriptor.prefix]: descriptor };

const qualifiedType = (name) => `${descriptor.prefix}:${name}`;

export const PROCESS_SETTINGS = qualifiedType("ProcessSettings");
export const USER_TASK_SETTINGS = qualifiedType("UserTaskSettings");
export const SERVICE_TASK_SETTINGS = qualifiedType("ServiceTaskSettings");
export const CALL_ACTIVITY_SETTINGS = qualifiedType("CallActivitySettings");
export const VARIABLE = qualifiedType("Variable");
export const INPUT_MAPPING = qualifiedType("InputMapping");
export const OUTPUT_MAPPING = qualifiedType("OutputMapping");
