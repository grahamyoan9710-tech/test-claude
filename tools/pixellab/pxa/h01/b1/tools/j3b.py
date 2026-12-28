from j3 import *
p=[list(x) for x in poses]
# f2 = deeper coil: hips 4 px lower, chest turned back
p[1]=P((117,154),(125,140),(103,153),(93,129),(117,101),(131,154),(147,130),(123,99),(113,188),(98,214),(96,235),(130,187),(152,213),(156,235))
q=[p[0],p[0],p[1],p[2],p[3],p[3],p[4],p[5],p[5]]
run('j3b',q,[21,22,23,24,25,26],'overhead two-handed downward cut')
