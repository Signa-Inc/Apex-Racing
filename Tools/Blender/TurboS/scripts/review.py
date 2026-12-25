for j,keys in enumerate([['front','rear','side','face','back','top'],['lensL','flankL','highL','fender','nose','quarter','blade','cabin','wheel','vents','mirrorL','seat','duct','arch'],['low','aft','side','arch','lensL','lensR','skimL','skimR','hub','rearhub','nose','quarter']]):
    def mini(k):
        if j==2:return readpic('green_'+prefix+k)
        if k=='fender':return readpic('stripe_'+prefix+k)
        a=readpic(prefix+k)
        return a*.2+readpic('clear_'+prefix+k)*.8
    png('work/'+prefix+str(j)+'.png',np.vstack([np.hstack([mini(k)[::3,::3] for k in keys[i:i+2]]) for i in range(0,len(keys),2)]))
