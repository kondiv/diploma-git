// Рассчитывает размеры страницы и рабочей области документа для редактора.
import type { DocumentStyleDefinition } from '../api/models/documents';

export function pageMetrics(definition?: DocumentStyleDefinition) {
  const page = definition?.layout.page;
  const short = page?.size === 'A3' ? 297 : 210;
  const long = page?.size === 'A3' ? 420 : 297;
  return {
    width: page?.widthMm ?? (page?.orientation === 'Landscape' ? long : short),
    height: page?.heightMm ?? (page?.orientation === 'Landscape' ? short : long),
    left: page?.marginLeftMm ?? 30,
    right: page?.marginRightMm ?? 15,
    top: page?.marginTopMm ?? 20,
    bottom: page?.marginBottomMm ?? 20,
  };
}
