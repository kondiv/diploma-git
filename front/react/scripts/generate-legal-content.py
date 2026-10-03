"""
Генерирует `src/content/legal/documents.ts` из .docx-файлов в `docs/contracts`.

Источник истины — сами .docx. После правки документа выполните из `front/react`:

    python scripts/generate-legal-content.py

и увеличьте LEGAL_DOCUMENTS_VERSION в сгенерированном файле, чтобы пользователи
подтвердили согласие заново.
"""

import json
import os
import re
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))  # front/react
REPO = os.path.dirname(os.path.dirname(ROOT))
SRC = os.path.join(REPO, 'docs', 'contracts')
DST = os.path.join(ROOT, 'src', 'content', 'legal', 'documents.ts')


DOCS = [
    {
        'file': 'Согласие на обработку.docx',
        'id': 'personal-data-consent',
        'title': 'Согласие на обработку персональных данных',
        'short': 'Согласие на обработку персональных данных',
        'checkbox': 'Я даю согласие на обработку персональных данных',
    },
    {
        'file': 'Персональные данные.docx',
        'id': 'privacy-policy',
        'title': 'Политика конфиденциальности',
        'short': 'Политика конфиденциальности',
        'checkbox': 'Я ознакомился с политикой конфиденциальности и принимаю её',
    },
    {
        'file': 'Согласие cookie.docx',
        'id': 'cookie-consent',
        'title': 'Соглашение об использовании cookie-файлов',
        'short': 'Соглашение о cookie-файлах',
        'checkbox': 'Я согласен с использованием cookie-файлов',
    },
]


PARAGRAPH_RE = re.compile(r'<w:p\b[^>]*>.*?</w:p>|<w:p\b[^>]*/>', re.S)
RUN_RE = re.compile(r'<w:r\b[^>]*>.*?</w:r>', re.S)
# Перенос строки внутри абзаца. Разные редакторы пишут его как <w:br/> или
# <w:br w:type="textWrapping"/> — учитываем оба варианта.
BREAK_RE = re.compile(r'<w:br\b[^>]*/>')
TEXT_RE = re.compile(r'<w:t[^>]*>(.*?)</w:t>', re.S)

ENTITIES = [('&amp;', '&'), ('&lt;', '<'), ('&gt;', '>'), ('&quot;', '"'), ('&#39;', "'")]


def clean(text):
    for entity, char in ENTITIES:
        text = text.replace(entity, char)
    text = re.sub(r'\s+', ' ', text).strip()
    return text.replace(' ;', ';').replace(' .', '.').replace(' ,', ',')


def lines_of(path):
    """
    Возвращает логические строки документа: (текст, является ли строка пунктом списка Word).

    Абзацем считается <w:p>; внутри него <w:br/> тоже начинает новую строку —
    документы бывают свёрстаны и так, и так.
    """
    xml = zipfile.ZipFile(path).read('word/document.xml').decode('utf-8')
    result = []
    for paragraph in PARAGRAPH_RE.findall(xml):
        numbered = '<w:numPr' in paragraph
        chunks = ['']
        for run in RUN_RE.findall(paragraph):
            for index, part in enumerate(BREAK_RE.split(run)):
                if index:
                    chunks.append('')
                chunks[-1] += ''.join(TEXT_RE.findall(part))
        for chunk in chunks:
            text = clean(chunk)
            if text:
                result.append((text, numbered))
    return result


HEADING = re.compile(r'^(\d+)\.\s+(.+)$')
# Заголовок раздела — короткая строка без точки в конце. Всё, что длиннее или
# выглядит как предложение, считаем текстом раздела без собственного заголовка.
HEADING_MAX_LENGTH = 80
# Заголовок, к которому в исходнике приклеилась вводная фраза:
# «4. Цели использования cookie-файлов Cookie-файлы используются для:».
GLUED_LEAD_IN = re.compile(r'^(.*?[а-яёa-z]) ([А-ЯЁA-Z].*:)$')


def looks_like_heading(text):
    return len(text) <= HEADING_MAX_LENGTH and not text.endswith('.')


def split_glued_lead_in(title):
    """Отделяет вводную фразу, слипшуюся с заголовком раздела."""
    if not title.endswith(':'):
        return title, None
    match = GLUED_LEAD_IN.match(title)
    if not match:
        return title, None
    return match.group(1), match.group(2)


def split_inline_list(text):
    """
    Абзац вида «Вводная фраза: пункт; пункт; пункт.» разбираем на вводный абзац
    и список — в исходнике такие перечисления иногда записаны одной строкой.
    """
    head, sep, tail = text.partition(': ')
    if not sep or tail.count('; ') < 2:
        return None
    items = [item.strip().rstrip(';').rstrip('.') for item in tail.split('; ')]
    items = [item for item in items if item]
    if len(items) < 3:
        return None
    return head + ':', items



def last_is_list(target):
    return bool(target) and target[-1]['type'] == 'list'


def is_list_item(text, target):
    """
    Пункт перечисления, не размеченный средствами Word: начинается со строчной буквы
    и заканчивается ';'. Последний пункт оканчивается точкой — его узнаём по открытому списку выше.
    """
    if not text or not text[0].islower():
        return False
    return text.endswith(';') or (text.endswith('.') and last_is_list(target))


def split_lead_in(text):
    """
    В исходнике первый пункт списка иногда склеен со вводной фразой в одну строку
    («... в том числе: первый пункт;»). Разделяем по первому двоеточию.
    """
    if text[0].islower() or not text.endswith(';'):
        return None
    head, sep, tail = text.partition(': ')
    if not sep or not tail or not tail[0].islower():
        return None
    return head + ':', tail


def build(lines):
    intro = []
    sections = []
    current = None

    def open_section(number, title):
        section = {'number': number, 'title': title, 'blocks': []}
        sections.append(section)
        return section

    for text, numbered in lines:
        heading = HEADING.match(text)
        if heading and not numbered:
            number, title = heading.group(1), heading.group(2)
            if looks_like_heading(title):
                title, lead_in = split_glued_lead_in(title)
                current = open_section(number, title)
                if lead_in:
                    current['blocks'].append({'type': 'paragraph', 'text': lead_in})
            else:
                # Раздел без собственного заголовка: номер остаётся в тексте абзаца.
                current = open_section(number, '')
                current['blocks'].append({'type': 'paragraph', 'text': text})
            continue

        target = current['blocks'] if current else intro

        if numbered:
            item = text.rstrip(';')
            if last_is_list(target):
                target[-1]['items'].append(item)
            else:
                target.append({'type': 'list', 'items': [item]})
            continue

        inline_list = split_inline_list(text)
        if inline_list:
            head, items = inline_list
            target.append({'type': 'paragraph', 'text': head})
            target.append({'type': 'list', 'items': items})
            continue

        lead_in = split_lead_in(text)
        if lead_in:
            head, tail = lead_in
            target.append({'type': 'paragraph', 'text': head})
            target.append({'type': 'list', 'items': [tail.rstrip(';')]})
            continue

        if is_list_item(text, target):
            item = text.rstrip(';')
            if last_is_list(target):
                target[-1]['items'].append(item)
            else:
                target.append({'type': 'list', 'items': [item]})
        else:
            target.append({'type': 'paragraph', 'text': text})

    intro_texts = [block['text'] for block in intro if block['type'] == 'paragraph']
    return intro_texts, sections


docs = []
for d in DOCS:
    lines = lines_of(os.path.join(SRC, d['file']))
    intro, sections = build(lines)
    docs.append({
        'id': d['id'],
        'title': d['title'],
        'shortTitle': d['short'],
        'checkboxLabel': d['checkbox'],
        'sourceFile': d['file'],
        'intro': intro,
        'sections': sections,
    })

body = json.dumps(docs, ensure_ascii=False, indent=2)
ts = f'''/**
 * Тексты юридических документов, показываемых в окне согласия.
 *
 * ВНИМАНИЕ: файл сгенерирован из .docx в `docs/contracts` и правится там же —
 * исходники остаются источником истины. Изменив документ, перегенерируйте этот файл
 * и увеличьте `LEGAL_DOCUMENTS_VERSION`, чтобы пользователи подтвердили согласие заново.
 */

export interface LegalParagraph {{
  type: 'paragraph';
  text: string;
}}

export interface LegalList {{
  type: 'list';
  items: string[];
}}

export type LegalBlock = LegalParagraph | LegalList;

export interface LegalSection {{
  /** Номер пункта в исходном документе. */
  number: string;
  /** Заголовок пункта; пустой, если в документе у пункта нет названия. */
  title: string;
  blocks: LegalBlock[];
}}

export interface LegalDocument {{
  id: string;
  /** Полное название документа — заголовок в окне чтения. */
  title: string;
  /** Короткое название — подпись в списке документов и в футере. */
  shortTitle: string;
  /** Формулировка рядом с чекбоксом в окне согласия. */
  checkboxLabel: string;
  /** Имя исходного файла в `docs/contracts`. */
  sourceFile: string;
  /** Вводные абзацы до первого пронумерованного пункта. */
  intro: string[];
  sections: LegalSection[];
}}

/**
 * Версия комплекта документов. Увеличивайте при изменении любого из текстов:
 * сохранённое согласие другой версии считается недействительным.
 */
export const LEGAL_DOCUMENTS_VERSION = 1;

export const legalDocuments: LegalDocument[] = {body};
'''

os.makedirs(os.path.dirname(DST), exist_ok=True)
open(DST, 'w', encoding='utf-8', newline='\n').write(ts)
print('written', DST)
for d in docs:
    print(d['id'], '| sections:', len(d['sections']), '| intro:', len(d['intro']))
