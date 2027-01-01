import { describe, it, expect } from 'vitest';
import { checkStrict } from './strict';
import { parse } from './parser/index';
import { LayoutEngine } from './renderer/layout';
import { getTheme } from './renderer/theme';

const messages = (body: string, screens: string[] = []): string[] =>
  checkStrict(parse('wireframe clean\n' + body + '\n/wireframe\n').document!, screens).map((e) => e.message);

describe('checkStrict', () => {
  it.each([
    ['    Button "A" widht=200', "Nothing reads the attribute 'widht'. Did you mean 'width'?"],
    ['    Button "A" constructor=1', "Nothing reads the attribute 'constructor'."],
    ['    Button "A" icon="save"', "Nothing reads the attribute 'icon'. Write the icon as '$name'."],
    ['    Checkbox "A" checked=true', "Nothing reads the attribute 'checked'. Write 'checked' as a bare word."],
    ['    Button "A" @Libary', "'@Libary' leads nowhere: no screen or id has that name. Did you mean 'Library'?"],
    ['    Button "A" @:bakc', "'@:bakc' is not a special target: use @:back, @:close, @:modal:<name> or @:drawer:<name>."],
  ])('reports %s', (body, message) => {
    expect(messages(body, ['Library'])).toEqual([message]);
  });

  it.each(['@library', '@:back', '@:close', '@:drawer:Library', '@txtName'])('accepts the target %s', (target) => {
    expect(messages(`    Button "A" ${target}\n    TextInput :txtName`, ['Library'])).toEqual([]);
  });
});

describe('Spacer in a Horizontal', () => {
  const row = (body: string) => {
    const { document } = parse('wireframe clean\n    Horizontal gap=10 padding=0\n' + body + '\n    /Horizontal\n/wireframe\n');
    return new LayoutEngine(getTheme('clean')).calculateLayout(document!, 400, 600).children[0].children.map((c) => c.bounds);
  };

  it('pushes what follows to the far side', () => {
    const boxes = row('        Button "A" w=100\n        Spacer\n        Button "B" w=100');
    expect(boxes[2].x + boxes[2].width).toBe(400);
  });

  it.each([
    ['has its own width', '        Spacer w=30\n        Button "A" w=100', 30],
    ['has no room', '        Spacer\n        Button "A" w=500', 16],
    ['stands beside a child that takes the room', '        Spacer\n        Vertical\n            Label "A"\n        /Vertical', 16],
  ])('keeps its width when it %s', (_, body, width) => {
    expect(row(body)[0].width).toBe(width);
  });
});
