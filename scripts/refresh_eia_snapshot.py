"""Refresh the release's offline residential prices before building.
Uses EIA_API_KEY from the environment, or EIA's public DEMO_KEY for small checks.
Never prints or writes the key, request URL, or raw HTTP exception.
"""
import datetime, json, os, sys, urllib.parse, urllib.request
from decimal import Decimal
from pathlib import Path
STATES=set('AL AK AZ AR CA CO CT DE DC FL GA HI ID IL IN IA KS KY LA ME MD MA MI MN MS MO MT NE NV NH NJ NM NY NC ND OH OK OR PA RI SC SD TN TX UT VT VA WA WV WI WY US'.split())

def snapshot(data):
    rows=[r for r in data['response']['data'] if r.get('sectorid')=='RES' and r.get('stateid') in STATES]
    period=max(r['period'] for r in rows)
    datetime.datetime.strptime(period,'%Y-%m')
    rows=[r for r in rows if r['period']==period]
    if len(rows)!=52 or {r['stateid'] for r in rows}!=STATES:raise ValueError('Latest month lacks a complete set of 52 locations; prior snapshot retained.')
    prices=[]
    for row in rows:
        if row['price-units'] not in ('cents per kilowatt-hour','cents per kilowatthour'):raise ValueError('Unexpected price units.')
        price=Decimal(str(row['price']))/100
        if not price.is_finite() or price<=0:raise ValueError('Missing/invalid price.')
        prices.append(dict(State=row['stateid'],StateName=row['stateDescription'],Period=period,UsdPerKwh=float(price)))
    return dict(RetrievedUtc=datetime.datetime.now(datetime.timezone.utc).isoformat(),Source='https://api.eia.gov/v2/electricity/retail-sales/',Prices=sorted(prices,key=lambda p:p['State']))

def main():
    query=urllib.parse.urlencode({'api_key':os.environ.get('EIA_API_KEY','DEMO_KEY'),'frequency':'monthly','data[0]':'price','facets[sectorid][]':'RES','sort[0][column]':'period','sort[0][direction]':'desc','length':500})
    try:
        with urllib.request.urlopen('https://api.eia.gov/v2/electricity/retail-sales/data/?'+query,timeout=45) as response: result=snapshot(json.load(response))
    except Exception:
        sys.exit('EIA refresh failed. Check your connection/key and the API response schema; existing snapshot retained.')
    target=Path(__file__).resolve().parents[1]/'src/Pika/Assets/eia-residential.json'
    if target.exists() and json.loads(target.read_text())['Prices'][0]['Period']>result['Prices'][0]['Period']:sys.exit('Older EIA period rejected; existing snapshot retained.')
    temp=target.with_suffix('.json.tmp')
    try:
        temp.write_text(json.dumps(result,indent=2)+'\n');temp.replace(target)
    finally:
        temp.unlink(missing_ok=True)
    print('Updated offline EIA residential prices:',result['Prices'][0]['Period'],'(52 locations).')
if __name__=='__main__':main()
