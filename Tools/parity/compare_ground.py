import sys
e=[l.split(',') for l in open('ground_expected.csv').read().split('\n') if l]
a=[l.split(',') for l in open('ground_actual.csv').read().split('\n') if l]
assert len(e)==len(a),(len(e),len(a))
names=['forest R','forest G','forest B','world R','world G','world B'];worst=[(0,None)]*6;bad=0
for x,y in zip(e,a):
    assert x[1]==y[1] and x[2]==y[2]
    for i in range(6):
        d=abs(float(x[3+i])-float(y[3+i]))
        if d>worst[i][0]:worst[i]=(d,(x[1],x[2]))
        if d>1e-3:bad+=1
for n,w in zip(names,worst):print(n,'max abs diff %.3g'%w[0],w[1])
print('values differing by >1e-3 (of 255):',bad,'of',len(e)*6)
# The per-pixel prop shade field is normalised to [-1, 1].
se=[l.split(',') for l in open('shade_expected.csv').read().splitlines() if l]
sa=[l.split(',') for l in open('shade_actual.csv').read().splitlines() if l]
assert len(se)==len(sa),(len(se),len(sa))
shade_worst=(0,None)
shade_bad=0
shade_mismatches=[]
for x,y in zip(se,sa):
    assert x[1]==y[1] and x[2]==y[2]
    d=abs(float(x[3])-float(y[3]))
    if d>shade_worst[0]: shade_worst=(d,(x[1],x[2]))
    if d>1e-6:
        shade_bad+=1
        if len(shade_mismatches)<60: shade_mismatches.append((x[1],x[2],x[3],y[3],d))
print('prop ground shade max abs diff %.9g'%shade_worst[0],shade_worst[1])
for item in shade_mismatches: print('SHADE_DIFF', *item)
print('prop shade values differing by >1e-6:',shade_bad,'of',len(se))
sys.exit(1 if bad or shade_bad else 0)
