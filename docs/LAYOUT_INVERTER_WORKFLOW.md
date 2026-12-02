# Layout selection and inverter workflow — 2026-11-12

이번 버전은 배치 선택 → 독립 저장 → 인버터 비교/연결 → AC 계산을 지원합니다. 배터리와 일반 직렬 인버터 계산은 포함하지 않습니다.

## 연결 순서

1. 기존 PV Energy Calculator의 **DC Results**와 계산에 사용한 **Candidate Layout**을 Select PV Layout에 연결합니다.
2. Minimum Panel Energy는 계산 기간의 패널별 **kWh**입니다. **미만**만 제외하고 같은 값은 유지합니다. Exclude Panel IDs에는 원래 ID를 입력합니다.
3. Selected Layout과 Module Specifications를 PV Layout Snapshot에 연결하고 **Capture Layout**을 누릅니다. 이후 입력선을 끊어도 저장된 배치와 사양을 출력합니다. GH 파일 저장 시 함께 저장됩니다.
4. 빠른 비교에는 Selected DC Results를 사용합니다. 이는 기존 결과를 추린 것으로, 패널 제거 후 음영을 다시 계산한 결과는 아닙니다.
5. 최종 계산에는 Snapshot의 Final Layout을 PV Energy Calculator의 **PV Layout**에 연결하고, 저장된 Module Specifications와 기존 날씨/추가 주변 지오메트리를 연결합니다. 이전에 패널 상호 음영을 계산했다면 제거 후 재계산하는 것이 원칙입니다. 위치·방향·주변 장애물이 바뀌어도 재계산합니다. 남은 패널의 빛 조건이 확실히 같을 때만 기존 DC 결과를 재사용합니다. 자동으로 재계산 불필요를 보증하지 않습니다.
6. **Compare Inverter Options**에 DC Results를 연결하고 Compare를 누른 다음 후보를 선택합니다. 선택된 Electrical Config와 같은 DC Results/Losses를 PV AC Calculator에 연결합니다.
7. 직접 선택하려면 Select Inverter → PV Electrical Config → PV AC Calculator로 연결합니다. PV Electrical Config에는 같은 배치와 패널 사양이 필요합니다.

Selection Report, Validation Report, Comparison은 사람이 읽는 설명입니다. AC 계산에 필요한 데이터는 **Selected DC Results/DC Results**와 **Electrical Config**입니다.

## 컴포넌트 입력/출력

| Component | Inputs (order) | Outputs (order) |
|---|---|---|
| Select PV Layout | Candidate Layout; DC Results; Minimum Panel Energy (optional); Exclude Panel IDs (optional) | Selected Layout; Selected Panels; Analysis Faces; Panel Count; Total Panel Area; Total DC Energy; Panel DC Energy; Selected DC Results; Selection Report |
| PV Layout Snapshot | PV Layout; Module Specifications (both optional after Capture) | Final Layout; Panels; Module Specifications; Summary |
| Select Inverter | Product ID; Custom Inverter; Inverter Type; AC Rated Power; Nominal Efficiency; Maximum DC Voltage; MPPT Minimum Voltage; MPPT Maximum Voltage; Maximum Operating Current; Module Specifications | Inverter Specifications; Product; Available Products; Datasheet; Compatibility Report |
| PV Electrical Config | PV Layout; Module Specifications; Inverter Specifications; Connection Map (optional) | Electrical Config; Connection Summary; Inverter Count; Total AC Capacity; Validation Report |
| Compare Inverter Options | DC Results; Losses (optional); Product IDs (optional) | Inverter Specifications; Electrical Config; Comparison; Report |
| PV AC Calculator | DC Results; Electrical Config; Losses (optional) | Total AC Energy; Hourly AC Power; Monthly AC Energy; Loss Breakdown; Report |
| PV Energy Calculator | Existing ports retained; Candidate Layout renamed PV Layout | Existing ports retained; DC Results additionally carries geometry provenance |

Panel IDs 출력은 없습니다. **Panel DC Energy**는 `원래 ID: energy kWh` 형식이며 재번호를 부여하지 않습니다. Selected Panels / Snapshot Panels는 Bake 가능합니다. Bake된 Brep만으로는 ID·사양·계산 상태가 보존되지 않으므로 독립 시작점에는 Snapshot을 사용합니다. Snapshot을 다시 Capture하기 전에는 연결 입력이 바뀌어도 저장 결과가 바뀌지 않습니다.

## 인버터 선택과 사용자 사양

아래 드롭다운에 제품 이름, AC 용량, AC 전압과 DC MPPT 범위를 표시합니다. Product ID 연결이 드롭다운보다 우선하고, Custom Inverter=True가 제품 선택보다 우선합니다. 기본 10개 입력이며 숫자 사양 6개는 Custom 모드에서만 필수입니다.

우클릭 **Custom advanced inputs**로 MPPT Count, Maximum Short-Circuit Current, Advanced Specifications를 표시합니다. MPPT Count 기본값은 1입니다. 고급 JSON 예: `{"AcVoltage":120,"FrequencyHz":60}`. 추가 허용 항목은 `ChannelPowerLimitW` (알려진 채널별 AC 환산 한계 W), `PartialInputVerified` (제조사가 확인한 부분 입력 운전 여부)입니다. 모르는 값을 임의로 채우지 마세요. 입력 전류는 MPPT별 A, AC 정격은 **인버터 한 대 전체의 W**, 효율은 %입니다.

제품 목록: APsystems EZ1-LV (120 V/60 Hz), Enphase IQ8M 및 IQ8A의 해당 240 V/60 Hz 버전. 각 제품의 Datasheet 출력에 출처와 효율 모델 가정이 있습니다. 제품별 peak/CEC 효율을 일반 PVWatts 곡선의 대리 값으로 사용하며 제조사 성능 곡선 그대로는 아닙니다. Compare의 기본 AC 목표는 120 V이며 우클릭으로 240 V를 선택할 수 있습니다. 적합한 후보가 없으면 이유를 표시하며 다른 전압 제품으로 몰래 대체하지 않습니다.

Compare는 자동 최적 설계가 아니라 **사양 검사 → 패널별 독립 MPPT 배정 → 인버터 대수 계산 → 시간별 AC/클리핑 비교**입니다. 사용자가 후보를 선택합니다. 입력이 바뀌면 이전 선택을 무효화하고 다시 Compare해야 합니다. 손실 입력을 생략하면 DC/AC 배선 손실 0% 가정을 명시합니다. DC에서 이미 적용한 soiling은 중복 적용하지 않습니다.

## 연결과 모델 한계

Connection Map 예: `INV01 | 1 | S1 | P01`. 순서는 인버터 ID | 1부터 시작하는 MPPT 번호 | 스트링 ID | 패널 ID입니다. 비워두면 패널 순서대로 독립 채널 하나에 패널 하나를 배정합니다. `P01,P02`는 직렬, 같은 인버터/MPPT의 여러 행은 병렬 스트링을 뜻하지만, 이번 버전에서는 이런 다중 패널 채널을 검사하고 **계산은 거부**합니다.

제공된 410 W 패널 참고값(Voc 37.41 V, Vmp 31.38 V, Imp 13.07 A, Isc 13.90 A)은 EZ1-LV 단일 채널의 STC 기본 검사를 통과합니다. 패널 2장을 직렬 연결하면 Voc 74.82 V, 병렬 연결하면 Isc 27.8 A로 해당 제품 한계를 초과합니다. 따라서 패널 3장을 EZ1-LV 한 대에 연결하는 구성은 허용하지 않습니다. 자동 배정은 두 대이며, 한 대의 입력 하나가 비는 운전은 제조사 확인 전 **검증되지 않은 시뮬레이션 가정**으로 표시합니다.

전압/전류 검사는 STC 기준의 예비 검사입니다. 추운 날의 Voc 상승, 더운 날의 Vmp 하락, 기동 조건, 시간별 전류 제한, 세부 I–V 곡선, 실제 회로 보호 및 계통 접속을 완전하게 검증하지 않습니다. EZ1-LV의 알려지지 않은 채널별 전력 분배를 임의의 450 W 제한으로 가정하지 않고 총 900 W 한계를 적용합니다. 부분 입력 성능은 과대평가될 수 있습니다. 패널별 AC는 합산 AC를 비례 배분한 값입니다.

## 기존 파일과 검증

기존 Select Inverter / PV Electrical Config의 GUID와 동작을 숨겨진 Legacy 컴포넌트로 보존했습니다. 기존 GH 파일은 기존 포트를 유지합니다. 새 기능을 쓰려면 툴바에서 새 컴포넌트를 배치하고 연결을 옮기세요. 기존 단일 패널 인버터 설정은 계속 지원합니다.

Rhino 8 Mac / .NET 10.0.8에서 138개 레이아웃·인버터 검사와 43개 지오메트리 검사 통과. 임계값 경계, ID 정합성, 스냅샷 연결 해제 및 저장/복원, 인버터별 클리핑, 손실 합계, 잘못된 연결 거부, 비교 결과 무효화 등을 검사했습니다. 전체 기존 테스트 모음에는 삭제된 옛 컴포넌트 참조가 있어 이 두 검사 모음을 명시적으로 실행했습니다. 이 검증은 현장 성능 검증이나 실제 연간 발전량 검증을 대신하지 않습니다. UI의 실제 화면 배치에 대한 최종 수동 확인은 필요합니다.

예전 `Pika_Layout_Inverter_Demo.gh` 예제는 레거시 컴포넌트를 사용하므로 저장소에서 제거했습니다. 새 워크플로는 **Pika Templates** 컴포넌트에서 *Full Energy & Bill* 템플릿을 삽입해 시작하세요.

소스 재검사: Rhino Python 3 ScriptEditor에서 `scripts/run_layout_inverter_checks.py` 실행 (Grasshopper 먼저 시작). 빌드: `scripts/build_in_rhino.py`. 현재 제공 바이너리는 .NET 10 런타임에서 컴파일했으며 이전 Rhino 런타임이나 Windows에서는 재빌드/추가 확인이 필요합니다.

## 출력 간소화 업데이트

PV AC Calculator는 5개 출력만 제공합니다. Monthly AC Energy는 `2026-01: 123.456 kWh` 형식의 월별 텍스트 목록입니다. 별도의 Months, AC Results, Hourly AC Values 출력은 제거했습니다. 내부 AC 계산식과 비교 계산은 유지합니다. Select PV Layout의 세 번째 출력은 Analysis Faces로, Candidate Layout과 동일하게 Panels 바로 다음에 위치합니다. 선택된 패널의 전체 직사각형 전면이며 실제 셀 면적은 아닙니다.

두 컴포넌트는 출력 위치 변경으로 기존 연결이 잘못 해석되지 않도록 새 식별자를 사용합니다. 기존 GH 파일은 이전 출력 구성을 유지합니다. 업데이트 후 툴바에서 PV AC Calculator와 Select PV Layout을 새로 배치하고 이름에 따라 연결을 옮기세요.

Compare Inverter Options의 Product IDs는 정확한 카탈로그 ID 문자열 목록입니다. 예: EZ1-LV, IQ8M-72-M-US, IQ8A-72-M-US. Select Inverter의 Product는 설명문이므로 연결하지 않습니다. Available Products는 전체 ID 목록이므로 연결 가능하지만 선택된 제품 하나를 의미하지는 않습니다. 비워두면 전체 카탈로그를 사용합니다. AC 전압 목표와 패널 호환성에 따라 후보가 제외됩니다.
