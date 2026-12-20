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
sys.exit(1 if bad else 0)
