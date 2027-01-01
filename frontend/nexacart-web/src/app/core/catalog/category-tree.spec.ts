import { category } from '../../testing/catalog';
import { possibleParents, toCategoryTree } from './category-tree';

describe('category tree', () => {
  const fashion = category('1', 'Fashion');
  const men = category('2', 'Men', '1');
  const shoes = category('3', 'Shoes', '2');
  const home = category('4', 'Home');
  // The server's order isn't the order of the tree.
  const tree = toCategoryTree([home, fashion, shoes, men]);

  const parentsOf = (id: string | null) =>
    possibleParents(tree, id).map((node) => node.category.name);

  it('puts each category below its parent, and keeps the order', () => {
    expect(tree.map((node) => node.category)).toEqual([home, fashion]);
    expect(tree[1].children[0].children[0].path).toEqual([fashion, men, shoes]);
  });

  it('allows a new category everywhere above the deepest level', () => {
    const deepest = category('5', 'Running', '3');
    const parents = possibleParents(toCategoryTree([fashion, men, shoes, deepest]), null);

    expect(parents.map((node) => node.category)).toEqual([fashion, men, shoes]);
  });

  it('never offers the category itself or what is below it', () => {
    expect(parentsOf('1')).toEqual(['Home']);
    expect(parentsOf('2')).toEqual(['Home', 'Fashion']);
  });

  it('counts the levels that move with a category', () => {
    const chain = [category('6', 'A'), category('7', 'B', '6'), category('8', 'C', '7')];
    const parents = possibleParents(toCategoryTree([fashion, men, shoes, ...chain]), '6');

    // A brings two levels with it, so only a main category has room.
    expect(parents.map((node) => node.category)).toEqual([fashion]);
  });
});
