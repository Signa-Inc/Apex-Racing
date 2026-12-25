exec(open('measure.py').read().split('for i in [0,1')[0])
for i in (40,39,41):
 a=arr[i]*1000
 a=a[(a[:,0]>791)&(a[:,2]>805)&(a[:,1]>-400)&(a[:,1]<0)]
 print('MIR',i)
 for x in range(800,991,15):
    b=a[abs(a[:,0]-x)<8]
    if len(b):print(x,b.min(0).round(),b.max(0).round())

