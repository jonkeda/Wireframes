/**
 * The strict check: what the language accepts and then ignores. An attribute nothing reads, and a target
 * (`@name`) no screen or id answers to. The same as the .NET `StrictCheck`, message for message.
 */
import { KEYWORDS, isModifierToken, ownValue } from './lexer/index.js';
import type { SourceLocation } from './lexer/index.js';
import type { DocumentNode, ElementNode } from './parser/index.js';

/** The attributes the parser or the renderer reads, on any element (`StrictCheck.cs` has the same list) */
export const KNOWN_ATTRIBUTES: readonly string[] = [
  'align', 'canvas', 'cols', 'current', 'dock', 'gap', 'grid', 'h', 'height', 'justify', 'label', 'level', 'max',
  'min', 'padding', 'page', 'placeholder', 'rows', 'show', 'size', 'steps', 'title', 'tooltip', 'total', 'type',
  'value', 'variant', 'w', 'width', 'x', 'y',
];

/** An error of the strict check, at the start of its element */
export interface StrictError {
  message: string;
  location: SourceLocation;
}

/**
 * Check a document.
 *
 * @param screens the names of the other screens a target may lead to; upper and lower case are the same
 */
export function checkStrict(document: DocumentNode, screens: readonly string[] = []): StrictError[] {
  const elements: ElementNode[] = [];
  collect(document.children, elements);
  for (const section of document.dataSections) {
    collect(section.componentBody, elements);
  }

  const ids = elements.map((element) => element.id).filter((id): id is string => !!id);
  const names = [...ids, ...screens];
  const idSet = new Set(ids);
  const screenSet = new Set(screens.map((screen) => screen.toLowerCase()));

  const errors: StrictError[] = [];
  for (const element of elements) {
    for (const name of Object.keys(element.attributes ?? {})) {
      if (!KNOWN_ATTRIBUTES.includes(name)) {
        errors.push({ message: `Nothing reads the attribute '${name}'.${attributeHint(name)}`, location: element.start });
      }
    }
    const problem = element.navigation ? targetProblem(element.navigation, idSet, screenSet, names) : undefined;
    if (problem) {
      errors.push({ message: problem, location: element.start });
    }
  }
  return errors;
}

function attributeHint(name: string): string {
  if (name === 'icon') {
    return " Write the icon as '$name'.";
  }
  const keyword = ownValue(KEYWORDS, name);
  return keyword !== undefined && isModifierToken(keyword)
    ? ` Write '${name}' as a bare word.`
    : didYouMean(name, KNOWN_ATTRIBUTES);
}

function targetProblem(
  target: string,
  ids: ReadonlySet<string>,
  screens: ReadonlySet<string>,
  names: readonly string[]
): string | undefined {
  if (target === ':back' || target === ':close') {
    return undefined;
  }
  let name = target;
  if (target.startsWith(':')) {
    name = /^:(?:modal|drawer):([^]+)$/.exec(target)?.[1] ?? '';
    if (!name) {
      return `'@${target}' is not a special target: use @:back, @:close, @:modal:<name> or @:drawer:<name>.`;
    }
  }
  return ids.has(name) || screens.has(name.toLowerCase())
    ? undefined
    : `'@${target}' leads nowhere: no screen or id has that name.${didYouMean(name, names)}`;
}

function collect(from: readonly ElementNode[] | undefined, into: ElementNode[]): void {
  for (const element of from ?? []) {
    into.push(element);
    if (element.type === 'Conditional') {
      collect(element.thenChildren, into);
      collect(element.elseChildren, into);
    } else {
      collect(element.children as ElementNode[] | undefined, into);
    }
  }
}

/** The first of the nearest names, when it is near: one slip, or one in every three letters */
function didYouMean(name: string, candidates: readonly string[]): string {
  if (name.length < 3) {
    return '';
  }
  let nearest = Math.max(1, Math.floor(name.length / 3)) + 1;
  let best: string | undefined;
  for (const candidate of candidates) {
    const d = candidate.length < 3 ? nearest : distance(name.toLowerCase(), candidate.toLowerCase());
    if (d < nearest) {
      nearest = d;
      best = candidate;
    }
  }
  return best === undefined ? '' : ` Did you mean '${best}'?`;
}

/** The slips between two words: a letter more, less, other, or two next to each other changed about */
function distance(a: string, b: string): number {
  const d: number[][] = [];
  for (let i = 0; i <= a.length; i++) {
    d.push([]);
    for (let j = 0; j <= b.length; j++) {
      if (i === 0 || j === 0) {
        d[i][j] = i + j;
        continue;
      }
      let least = Math.min(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + (a[i - 1] === b[j - 1] ? 0 : 1));
      if (i > 1 && j > 1 && a[i - 1] === b[j - 2] && a[i - 2] === b[j - 1]) {
        least = Math.min(least, d[i - 2][j - 2] + 1);
      }
      d[i][j] = least;
    }
  }
  return d[a.length][b.length];
}
