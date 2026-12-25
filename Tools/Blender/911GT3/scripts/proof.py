exec(open('compare.py',encoding='utf-8-sig').read().split('def envelope')[0])
def tile(keys,scale=3):
    return np.hstack([readpic(k)[::scale,::scale] for k in keys])
png('work/'+prefix+'proof.png',np.vstack([tile(['clear_'+prefix+k for k in lamps[j:j+4]]) for j in (0,4)]+[tile([prefix+'lensL','stripe_'+prefix+'fender','clear_'+prefix+'wheel','clear_'+prefix+'cabin']),tile(['green_'+prefix+k for k in ('low','aft','hub','face')])]))


print('TOTAL',sum(counts.values()),flush=True)
