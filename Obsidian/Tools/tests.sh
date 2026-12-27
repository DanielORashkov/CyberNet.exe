#!/bin/bash
# tests.sh <copy> <name> "<Class;Class>" : runs these PlayMode test classes in W:\<copy>, results in w/<name>.xml, and lists what failed.
S=/c/path/to/scratch   # set this first
powershell -NoProfile -ExecutionPolicy Bypass -Command "& '$(cygpath -w $S/touch/unity.ps1)' -Log 'W:\\$2.log' -Project 'W:\\$1' -ShotDir 'W:\\shots_$2' -UnityArgs '-runTests','-testPlatform','PlayMode','-testResults','W:\\$2.xml','-testFilter','\"$3\"'"
python - $S/w/$2.xml <<'P'
import sys,xml.etree.ElementTree as E
r=E.parse(sys.argv[1]).getroot(); print(sys.argv[1].split('/')[-1],'total',r.get('total'),'passed',r.get('passed'),'failed',r.get('failed'),'skipped',r.get('skipped'),r.get('duration')+'s')
for c in r.iter('test-case'):
    if c.get('result')=='Failed':
        m=(c.findtext('failure/message') or '').strip().replace('\n',' ')
        print('  FAIL',c.get('fullname'),'|',m[:230])
P
grep -m5 -E "error CS|Scripts have compiler errors" $S/w/$2.log
exit 0
