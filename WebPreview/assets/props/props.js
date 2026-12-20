// Preview props (Menu > Display > "Preview props").
// To add your own: drop the PNG (transparent background) into this folder and add a line below.
//   id    any name          file  file name in this folder       count  how many get scattered
//   ay    where the ground contact sits in the picture (0 = top, 1 = bottom)
//   fx/fz footprint half-size as a share of the picture width (only used for depth sorting)
// You can also just drag image files onto the game page, or use "Add images..." in the menu, for a quick look.
window.PROP_FILES=[
  {id:'stump',  file:'stump.png',  count:5, ay:.84, fx:.36, fz:.26},
  {id:'log',    file:'log.png',    count:5, ay:.78, fx:.40, fz:.20},
  {id:'hollow', file:'hollow.png', count:5, ay:.80, fx:.38, fz:.22},
  // ===== SPECIAL TERRAIN ONLY: bushes, group A (map 1). Not for general maps. =====
  {id:'special_bush_a_r1c3', file:'special_bush_a_r1c3.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_a_r3c1', file:'special_bush_a_r3c1.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_a_r3c3', file:'special_bush_a_r3c3.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_a_r1c4', file:'special_bush_a_r1c4.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_a_r2c4', file:'special_bush_a_r2c4.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_a_r3c4', file:'special_bush_a_r3c4.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_a_r4c4', file:'special_bush_a_r4c4.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_a_r4c2', file:'special_bush_a_r4c2.png', count:0, ay:.62, fx:.34, fz:.22},

  // ===== SPECIAL TERRAIN ONLY: bushes, group B (map 2). Not for general maps. =====
  {id:'special_bush_b_r1c1', file:'special_bush_b_r1c1.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_b_r1c2', file:'special_bush_b_r1c2.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_b_r2c1', file:'special_bush_b_r2c1.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_b_r2c2', file:'special_bush_b_r2c2.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_b_r2c3', file:'special_bush_b_r2c3.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_b_r3c2', file:'special_bush_b_r3c2.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_b_r4c1', file:'special_bush_b_r4c1.png', count:0, ay:.62, fx:.34, fz:.22},
  {id:'special_bush_b_r4c3', file:'special_bush_b_r4c3.png', count:0, ay:.62, fx:.34, fz:.22},
  // ===== SAVED, NOT PLANTED: creatures (count 0 = in the library only; raise count to scatter) =====
  {id:'creature_berry_brute', file:'creature_berry_brute.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'creature_mushroom', file:'creature_mushroom.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'creature_pitcher_plant', file:'creature_pitcher_plant.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'creature_pumpkin_root', file:'creature_pumpkin_root.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'creature_spiky_berry', file:'creature_spiky_berry.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'creature_spiky_gourd', file:'creature_spiky_gourd.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  // ===== SAVED, NOT PLANTED: pickups and items =====
  {id:'item_apple', file:'item_apple.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'item_coin', file:'item_coin.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'item_flame_gem', file:'item_flame_gem.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'item_potion_health', file:'item_potion_health.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  {id:'item_vine_crate', file:'item_vine_crate.png', count:0, ay:0.86, fx:0.3, fz:0.2},
  // ===== SAVED, NOT PLANTED: terrain pieces =====
  {id:'terrain_rock_slab', file:'terrain_rock_slab.png', count:0, ay:0.55, fx:0.42, fz:0.28},
  // ===== v7: the two mushroom groupings supplied by the user (original artwork, only cropped from the sheet; placed in index.html SHOWLIST) =====
  {id:'berry_bush_small', file:'berry_bush_small.png', count:0, ay:.93, fx:.34, fz:.2},
  {id:'berry_bush_double', file:'berry_bush_double.png', count:0, ay:.93, fx:.34, fz:.2},
  {id:'berry_bush_double_mirror', file:'berry_bush_double_mirror.png', count:0, ay:.93, fx:.34, fz:.2},
  {id:'berry_bush_small_mirror', file:'berry_bush_small_mirror.png', count:0, ay:.93, fx:.34, fz:.2},
  {id:'stepstone_1', file:'stepstone_1.png', count:0, ay:.55, fx:.40, fz:.20},
  {id:'stepstone_2', file:'stepstone_2.png', count:0, ay:.55, fx:.40, fz:.20},
  {id:'stepstone_3', file:'stepstone_3.png', count:0, ay:.55, fx:.40, fz:.20},
  {id:'stepstone_3m', file:'stepstone_3m.png', count:0, ay:.55, fx:.40, fz:.20},
  {id:'stepstone_5', file:'stepstone_5.png', count:0, ay:.55, fx:.40, fz:.20},
  {id:'stepstone_5m', file:'stepstone_5m.png', count:0, ay:.55, fx:.40, fz:.20},
  {id:'mushroom_group_left',  file:'mushroom_group_left.png',  count:0, ay:.92, fx:.30, fz:.14},
  {id:'mushroom_group_right', file:'mushroom_group_right.png', count:0, ay:.92, fx:.30, fz:.14},
];
