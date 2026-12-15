export function catalogOptions(items = []) {
  const entries = new Map();
  for (const { id, name } of items) {
    if (id && !entries.has(id))
      entries.set(id, { value: id, label: name || id });
  }
  return [...entries.values()];
}
