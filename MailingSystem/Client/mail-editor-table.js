/* 
  This file creates a custom TipTap table extension that fixes keyboard navigation inside (RTL) tables, when writing Arabic.
*/
import { Table } from "@tiptap/extension-table";
import { Plugin, Selection, TextSelection } from "@tiptap/pm/state";
import {
  CellSelection,
  cellAround,
  nextCell,
  tableEditingKey,
} from "@tiptap/pm/tables";

function navigateRtlTable(view, event, cell) {
  const { state } = view;
  const { selection, doc } = state;
  const direction = event.key === "ArrowLeft" ? 1 : -1;
  const cellSelection = selection instanceof CellSelection;

  if (!cellSelection) {
    if (
      !(selection instanceof TextSelection) ||
      (!selection.empty && !event.shiftKey)
    )
      return false;

    const { $head } = selection;
    for (let depth = $head.depth - 1; depth > cell.depth; depth--) {
      const atEdge =
        direction > 0
          ? $head.indexAfter(depth) === $head.node(depth).childCount
          : $head.index(depth) === 0;
      if (!atEdge) return false;
    }

    const visualDirection = direction > 0 ? "left" : "right";
    if (!view.endOfTextblock(visualDirection)) return false;
  }

  let nextSelection;
  if (event.shiftKey) {
    const neighbor = nextCell(cell, "horiz", direction);
    if (!neighbor) return false;
    nextSelection = new CellSelection(
      cellSelection ? selection.$anchorCell : cell,
      neighbor,
    );
  } else if (cellSelection) {
    nextSelection = Selection.near(cell, direction);
  } else {
    const neighbor = nextCell(cell, "horiz", direction);
    const target = neighbor ?? cell;
    const startAfterCell = neighbor ? direction < 0 : direction > 0;
    const from = target.pos + (startAfterCell ? target.nodeAfter.nodeSize : 0);
    nextSelection = Selection.findFrom(doc.resolve(from), direction, true);
    if (!nextSelection) return false;
  }

  view.dispatch(state.tr.setSelection(nextSelection).scrollIntoView());
  return true;
}

export const MailEditorTable = Table.extend({
  addProseMirrorPlugins() {
    return this.parent().map((plugin) => {
      if (plugin.spec.key !== tableEditingKey) return plugin;

      // Replace the table's horizontal key handling while preserving native caret movement within text.
      return new Plugin({
        ...plugin.spec,
        props: {
          ...plugin.spec.props,
          handleKeyDown(view, event) {
            const horizontalArrow =
              event.key === "ArrowLeft" || event.key === "ArrowRight";
            if (
              horizontalArrow &&
              !event.altKey &&
              !event.ctrlKey &&
              !event.metaKey &&
              !event.isComposing
            ) {
              const { selection } = view.state;
              const cell =
                selection instanceof CellSelection
                  ? selection.$headCell
                  : cellAround(selection.$head);
              const table = cell && view.nodeDOM(cell.pos)?.closest("table");
              if (
                table &&
                table.ownerDocument.defaultView.getComputedStyle(table)
                  .direction === "rtl"
              ) {
                return navigateRtlTable(view, event, cell);
              }
            }

            return plugin.props.handleKeyDown(view, event);
          },
        },
      });
    });
  },
});
