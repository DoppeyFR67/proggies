"""Counts how often each byte pattern occurs in the game's code."""
import pefile,re,sys,json
pe=pefile.PE(sys.argv[1],fast_load=True); t=next(s for s in pe.sections if s.Name.startswith(b'.text')); code=t.get_data(); base=t.VirtualAddress
def find(sig):
    rx=b''.join(b'.' if x=='??' else re.escape(bytes([int(x,16)])) for x in sig.split()); return [m.start()+base for m in re.finditer(b'(?='+rx+b')',code,re.S)]
for n,s in json.load(open(sys.argv[2])).items():
    h=find(s); print(f"{'ok  ' if len(h)==1 else 'BAD '} {n}: {len(h)} {[hex(x) for x in h[:4]]}")
