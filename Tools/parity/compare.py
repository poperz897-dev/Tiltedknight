import sys
e=[l.split(',') for l in open('expected.csv').read().split('\n') if l]
a=[l.split(',') for l in open('actual.csv').read().split('\n') if l]
assert len(e)==len(a),(len(e),len(a))
worst={};bad=0
for x,y in zip(e,a):
    assert x[0]==y[0] and x[1]==y[1],(x[:3],y[:3])
    off={'H':4,'D':4,'V':4,'P':3,'J':2}[x[0]]
    for i in range(off,len(x)):
        d=abs(float(x[i])-float(y[i])); k=(x[0],i-off)
        if d>worst.get(k,(0,))[0]: worst[k]=(d,x[1],x[2])
        if d>1e-6: bad+=1
for k,v in sorted(worst.items()): print(k,'max abs diff %.3g'%v[0])
print('values differing by >1e-6:',bad,'of',sum(len(x)-{'H':4,'D':4,'V':4,'P':3,'J':2}[x[0]] for x in e))
sys.exit(1 if bad else 0)
