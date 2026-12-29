. ./gen.sh
D1="Weight on her back leg, body coiled, both fists held high in front of her near shoulder at ear height, beside her face, never in front of it."
D2="Long forward lunge, front knee bent, back leg straight, torso leaning in, both arms stretched forward at chest height at the moment of a diagonal downward strike, hair and coat blown back."
D3="Deep forward lunge at the end of a downward strike, torso bent forward, both fists low in front of her front knee, hair and coat swinging."
U1="Crouched low and coiled, torso turned back, both fists low beside her rear hip, front arm crossing her belly, ready to strike upward."
U2="Rising out of a forward lunge, both arms stretched forward and slightly up at chest height at the moment of an upward strike, hair and coat blown back."
U3="Standing tall at the end of an upward strike, back heel lifted, both arms stretched forward and up, both fists at face height well in front of her face."
for s in $1;do go jab10 _$s "$D1"& go jab11 _$s "$D2"& go jab12 _$s "$D3"& go jab20 _$s "$U1"& go jab21 _$s "$U2"& go jab22 _$s "$U3"& wait;done
