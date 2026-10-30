const PT_PER_MM = 72 / 25.4;
export const mmToPt = (mm: number) => Math.round(mm * PT_PER_MM * 20) / 20;
export const ptToMm = (pt: number) => Math.round(pt / PT_PER_MM * 100) / 100;

