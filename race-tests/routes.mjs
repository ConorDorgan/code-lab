// Writes routes.json, the way each course's checker finds from start to finish, for the bot in CourseBot.cs. Run it after changing a course.
import { readFileSync, writeFileSync } from 'node:fs';
import * as R from '../editor/rules.js';
const here = f => new URL(f, import.meta.url);
const maps = R.parse(readFileSync(here('../core/Runtime/Resources/sections.txt'), 'utf8'));
const routes = Object.fromEntries(maps.map(m => [m.id, R.check(m).route.map(s => ({ piece: s.piece, wall: !!s.axis, side: s.side || 0, y: s.y, x0: s.x[0], x1: s.x[1], z0: s.z[0], z1: s.z[1] }))]));
writeFileSync(here('routes.json'), JSON.stringify(routes).replace(/\],/g, '],\n') + '\n');
