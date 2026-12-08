import test from 'node:test';
import assert from 'node:assert/strict';
import {
  setSlot,
  setMultipleSlots,
  extractEquippedFromLocker,
  normalizeTemplateId,
} from '../src/lib/loadout.ts';

const SLOTS_PREFIX = 'CosmeticLoadoutSlotTemplate:LoadoutSlot_';
const SCHEMA = 'CosmeticLoadout:LoadoutSchema_Character';

const baseLocker = {
  activeLoadoutGroup: {
    loadouts: {
      [SCHEMA]: {
        shuffleType: 'DISABLED',
        loadoutSlots: [
          {
            slotTemplate: `${SLOTS_PREFIX}Character`,
            equippedItemId: 'AthenaCharacter:old',
            itemCustomizations: [{ c: 1 }],
          },
          {
            slotTemplate: `${SLOTS_PREFIX}Backpack`,
            equippedItemId: 'AthenaBackpack:bag',
          },
        ],
      },
      'CosmeticLoadout:LoadoutSchema_Emotes': {
        shuffleType: 'DISABLED',
        loadoutSlots: [
          {
            slotTemplate: `${SLOTS_PREFIX}Emote_0`,
            equippedItemId: 'AthenaDance:EID_DanceMoves',
          },
        ],
      },
    },
  },
};

test('replaces one slot and preserves the rest including other schemas', () => {
  const out = setSlot(baseLocker, 'character', 'AthenaCharacter:new');
  const list = out[SCHEMA].loadoutSlots ?? [];
  assert.equal(list[0].equippedItemId, 'AthenaCharacter:new');
  assert.deepEqual(list[0].itemCustomizations, []);
  assert.equal(list[1].equippedItemId, 'AthenaBackpack:bag');
  assert.equal(
    out['CosmeticLoadout:LoadoutSchema_Emotes'].loadoutSlots?.[0]?.equippedItemId,
    'AthenaDance:EID_DanceMoves',
  );
});

test('adds a missing slot under its schema', () => {
  const out = setSlot({ activeLoadoutGroup: { loadouts: {} } }, 'pickaxe', 'AthenaPickaxe:new');
  assert.equal(out[SCHEMA].loadoutSlots?.[0]?.equippedItemId, 'AthenaPickaxe:new');
});

test('null removes only that slot', () => {
  const out = setSlot(baseLocker, 'character', null);
  assert.deepEqual(
    out[SCHEMA].loadoutSlots?.map((s) => s.slotTemplate),
    [`${SLOTS_PREFIX}Backpack`],
  );
});

test('setMultipleSlots updates multiple slots atomically', () => {
  const out = setMultipleSlots(baseLocker, {
    character: 'AthenaCharacter:CID_028_Athena_Commando_F',
    glider: 'AthenaGlider:Glider_ID_001',
    backpack: null,
  });
  const equipped = extractEquippedFromLocker({ activeLoadoutGroup: { loadouts: out } });
  assert.equal(equipped.character?.rawId, 'CID_028_Athena_Commando_F');
  assert.equal(equipped.glider?.rawId, 'Glider_ID_001');
  assert.equal(equipped.backpack, null);
});

test('normalizeTemplateId prepends prefix when omitted', () => {
  assert.equal(
    normalizeTemplateId('character', 'CID_028_Athena_Commando_F'),
    'AthenaCharacter:CID_028_Athena_Commando_F',
  );
  assert.equal(
    normalizeTemplateId('character', 'AthenaCharacter:CID_028_Athena_Commando_F'),
    'AthenaCharacter:CID_028_Athena_Commando_F',
  );
});
