# push.sh <copy> : the project's Assets go to the scratch copy (mirror; never back)
powershell -NoProfile -Command "robocopy 'E:\CyberNet.exe\Assets' 'W:\\$1\Assets' /MIR /MT:16 /NFL /NDL /NJH /NJS /NP | Out-Null"; echo "pushed to $1"
