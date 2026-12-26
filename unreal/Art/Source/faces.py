"""
Eight different faces. Made up, like the clubs: mixes of the base mesh's shape controls, nobody's likeness.
shape: the control and its share. skin: which photo skins, and how much of each. Both sides of a face use the same
number, apart from the small ASYMMETRY that every real face has.
"""
ASYMMETRY = 0.18
def both(**k): return {f'{s}-{n.replace("_", "-")}': x for n, x in k.items() for s in 'lr'}
FACES = [
    dict(name='01', skin={'young_caucasian_male2': .75, 'middleage_caucasian_male': .25}, hair='Swept', hair_colour='#3a2618', eyes='brownlight', brow='eyebrow009', stubble=.55,
         shape={'caucasian-male-young': .9, 'african-male-young': .1, 'head-rectangular': .6, 'chin-width-incr': .55, 'chin-prominent-incr': .45, 'nose-hump-incr': .35, 'nose-scale-vert-incr': .35,
                'forehead-temple-incr': .2, **both(cheek_bones_incr=.45, cheek_volume_decr=.35, eye_height2_decr=.25, eye_bag_incr=.15)}),
    dict(name='02', skin={'young_african_male': 1.0}, hair='Afro', hair_colour='#0d0b0a', eyes='brown', brow='eyebrow012', stubble=.25,
         shape={'african-male-young': 1.0, 'head-oval': .4, 'chin-jaw-drop-decr': .2, 'chin-width-incr': .2, 'nose-scale-horiz-incr': .1, 'mouth-scale-horiz-incr': .2,
                **both(cheek_bones_incr=.6, cheek_volume_decr=.25, eye_scale_incr=.1)}),
    dict(name='03', skin={'young_asian_male': .9, 'young_caucasian_male': .1}, hair='Crop', hair_colour='#14100e', eyes='brown', brow='eyebrow001', stubble=.08,
         shape={'asian-male-young': 1.0, 'head-oval': .3, 'chin-width-decr': .1, 'nose-hump-decr': .1, **both(cheek_bones_incr=.3, eye_scale_incr=.15)}),
    dict(name='04', skin={'young_african_male': .55, 'young_caucasian_male2': .45}, hair='Crop', hair_colour='#120e0c', eyes='brown', brow='eyebrow012', stubble=.75,
         shape={'african-male-young': .55, 'caucasian-male-young': .45, 'head-oval': .45, 'chin-width-incr': .15, 'chin-height-incr': .45, 'nose-hump-incr': .4, 'nose-point-width-incr': .3, 'nose-scale-vert-incr': .35,
                **both(cheek_bones_incr=.35, eye_height2_decr=.2)}),
    dict(name='05', skin={'young_caucasian_male': .8, 'middleage_caucasian_male': .2}, hair='Swept', hair_colour='#8a5a30', eyes='blue', brow='eyebrow009', stubble=.35,
         shape={'caucasian-male-young': .8, 'caucasian-male-old': .2, 'head-diamond': .6, 'chin-cleft-incr': .5, 'chin-height-incr': .55, 'chin-width-decr': .35, 'nose-point-up': .35, 'nose-hump-decr': .3, 'nose-scale-horiz-decr': .35, 'mouth-scale-horiz-incr': .3,
                **both(cheek_volume_decr=.6, cheek_bones_incr=.6, eye_eyefold_down=.3, eye_scale_incr=.2)}),
    dict(name='06', skin={'middleage_african_male': .8, 'young_african_male': .2}, hair=None, hair_colour='#0c0a09', eyes='brown', brow='eyebrow012', stubble=.95,
         shape={'african-male-young': .85, 'african-male-old': .12, 'head-square': .55, 'chin-width-incr': .65, 'chin-prominent-incr': .3, 'nose-scale-horiz-incr': .45, 'mouth-scale-horiz-incr': .3,
                **both(cheek_bones_incr=.35, cheek_volume_incr=.4, eye_height2_decr=.25)}),
    dict(name='07', skin={'middleage_asian_male': .55, 'young_african_male': .22, 'young_caucasian_male2': .23}, hair='Curls', hair_colour='#0f0c0b', eyes='brown', brow='eyebrow009', stubble=.85,
         shape={'caucasian-male-young': .4, 'asian-male-young': .4, 'african-male-young': .2, 'head-triangular': .45, 'nose-hump-incr': .75, 'nose-scale-vert-incr': .3, 'nose-point-down': .45, 'chin-width-decr': .3, 'chin-jaw-drop-decr': .25,
                **both(cheek_volume_decr=.6, eye_bag_incr=.2)}),
    dict(name='08', skin={'young_caucasian_male2': .45, 'young_african_male': .3, 'young_asian_male': .25}, hair='Curls', hair_colour='#1c130e', eyes='green', brow='eyebrow001', stubble=.3,
         shape={'caucasian-male-young': .35, 'african-male-young': .35, 'asian-male-young': .3, 'head-invertedtriangular': .7, 'chin-triangle': .55, 'nose-scale-horiz-incr': .35, 'nose-point-up': .25, 'mouth-upperlip-volume-incr': .2, 'mouth-lowerlip-volume-incr': .2,
                **both(cheek_bones_incr=.4)}),
]
BUILD = {'universal-male-young-averagemuscle-averageweight': .35, 'universal-male-young-maxmuscle-averageweight': .45, 'universal-male-young-averagemuscle-minweight': .20}
