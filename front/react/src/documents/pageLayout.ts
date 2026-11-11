import type { DocumentPageSetup, DocumentStyleDefinition } from '../api/models/documents';

/** Размеры листа в миллиметрах. `setup` — секция с другим форматом: поля остаются из стиля, как на сервере. */
export function pageMetrics(definition?: DocumentStyleDefinition, setup?: DocumentPageSetup | null) {
  const page = definition?.layout.page;
  const size = setup?.size ?? page?.size;
  const orientation = setup?.orientation ?? page?.orientation;
  const short = size === 'A3' ? 297 : 210;
  const long = size === 'A3' ? 420 : 297;
  return {
    width: orientation === 'Landscape' ? long : short,
    height: orientation === 'Landscape' ? short : long,
    left: page?.marginLeftMm ?? 30, right: page?.marginRightMm ?? 15,
    top: page?.marginTopMm ?? 20, bottom: page?.marginBottomMm ?? 20,
  };
}
