export interface DocumentSection {
  key: string;
  title: string;
  kind: 'TitlePage' | 'TableOfContents' | 'Structural' | 'Chapter' | 'Bibliography' | 'Appendix';
  headingLevel?: number | null;
  required: boolean;
  repeatable: boolean;
  children: DocumentSection[];
}

export interface DocumentStructure {
  schemaVersion: number;
  sections: DocumentSection[];
}

export interface DocumentTemplate {
  id: string; name: string; styleId: string; groupId: string | null;
  isSystem: boolean; structure: DocumentStructure;
}

export interface SaveDocumentTemplate {
  name: string; styleId: string; structure: DocumentStructure;
}
