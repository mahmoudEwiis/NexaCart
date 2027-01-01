import { Brand, Category } from '../core/catalog/catalog.models';

export const category = (
  id: string,
  name: string,
  parentId: string | null = null,
  changes: Partial<Category> = {},
): Category => ({
  id,
  name,
  nameAr: null,
  slug: name.toLowerCase(),
  description: null,
  descriptionAr: null,
  image: null,
  parentId,
  displayOrder: 0,
  isActive: true,
  ...changes,
});

export const brand = (id: string, name: string, changes: Partial<Brand> = {}): Brand => ({
  id,
  name,
  nameAr: null,
  slug: name.toLowerCase(),
  description: null,
  descriptionAr: null,
  logo: null,
  isActive: true,
  ...changes,
});
