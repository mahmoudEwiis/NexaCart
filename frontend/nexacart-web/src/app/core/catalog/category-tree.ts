import { Category } from './catalog.models';

/** The same limit as CategoryHierarchy.cs in the API. */
export const MAX_CATEGORY_DEPTH = 4;

export interface CategoryNode {
  readonly category: Category;
  /** From the main category down to this one. */
  readonly path: readonly Category[];
  readonly children: readonly CategoryNode[];
}

/** Turns the flat list into a tree, and keeps its order. */
export function toCategoryTree(categories: readonly Category[]): readonly CategoryNode[] {
  const below = (parentId: string | null, path: readonly Category[]): readonly CategoryNode[] =>
    categories
      .filter((category) => category.parentId === parentId)
      .map((category) => {
        const ownPath = [...path, category];
        return { category, path: ownPath, children: below(category.id, ownPath) };
      });
  return below(null, []);
}

/**
 * The places where a category fits: not below itself, and without making the tree too deep. The id is null for a new
 * category.
 */
export function possibleParents(
  tree: readonly CategoryNode[],
  id: string | null,
): readonly CategoryNode[] {
  const all = flattenTree(tree);
  const moved = all.find((node) => node.category.id === id);
  const levels = moved ? height(moved) : 1;
  return all.filter(
    (node) =>
      node.path.every((category) => category.id !== id) &&
      node.path.length + levels <= MAX_CATEGORY_DEPTH,
  );
}

/** Every category, each one before what is below it. */
export const flattenTree = (nodes: readonly CategoryNode[]): readonly CategoryNode[] =>
  nodes.flatMap((node) => [node, ...flattenTree(node.children)]);

const height = (node: CategoryNode): number => 1 + Math.max(0, ...node.children.map(height));
