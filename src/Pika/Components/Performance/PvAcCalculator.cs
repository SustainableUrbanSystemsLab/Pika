using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;

namespace PlugInSolar {
    public static class PvAcEngine {
        public static PvAcResult Calculate(PvDcResult dc, PvElectricalSettings config, PvLossSettings losses) {
            dc.Validate();
            config.Validate();
            losses.Validate();
            var inv = config.Inverter;
            var module = dc.Module;
            var assignments = PvInverterValidation.Resolve(config,dc);

            int hours = dc.IntervalStarts.Length;
            var result = new PvAcResult {
                WeatherSource=dc.WeatherSource,
                PanelIds = dc.PanelIds.ToArray(), IntervalStarts = dc.IntervalStarts.ToArray(),
                SolarElevation=dc.SolarElevation?.ToArray(), Latitude=dc.Latitude, Longitude=dc.Longitude,
                StepHours = dc.StepHours, PanelPowerW = new double[dc.PanelIds.Length][],
                ArrayPowerW = new double[hours]
            };
            double etaNominal = inv.EfficiencyPct / 100;
            double referenceDcW = inv.AcPowerW / etaNominal;
            double energyFactor = dc.StepHours / 1000;
            for(int p=0;p<dc.PanelIds.Length;p++)result.PanelPowerW[p]=new double[hours];
            var panelIndex=dc.PanelIds.Select((id,index)=>new{id,index}).ToDictionary(x=>x.id,x=>x.index);
            foreach(var group in assignments.GroupBy(c=>c.InverterId)) {
                var indices=group.Select(c=>panelIndex[c.PanelIds[0]]).ToArray();
                for(int hour=0;hour<hours;hour++) {
                    var channelInputs=indices.Select(p=>dc.PanelPowerW[p][hour]*(1-losses.DcWiringPct/100)).ToArray();
                    double source=indices.Sum(p=>dc.PanelPowerW[p][hour]);
                    double inverterInput=channelInputs.Sum(),unclipped=0;
                    if(inverterInput>0){double load=inverterInput/referenceDcW;double efficiency=etaNominal/0.9637*(-0.0162*load-0.0059/load+0.9858);unclipped=inverterInput*Math.Max(0,Math.Min(1,efficiency));}
                    var channelAc=channelInputs.Select(x=>inverterInput>0?unclipped*x/inverterInput:0).ToArray();
                    if(inv.ChannelPowerLimitW.HasValue)for(int k=0;k<channelAc.Length;k++)channelAc[k]=Math.Min(channelAc[k],inv.ChannelPowerLimitW.Value);
                    double cappedSum=channelAc.Sum(),clipped=Math.Min(unclipped,Math.Min(inv.AcPowerW,cappedSum));
                    double delivered=clipped*(1-losses.AcWiringPct/100);
                    for(int k=0;k<indices.Length;k++)result.PanelPowerW[indices[k]][hour]=cappedSum>0?delivered*channelAc[k]/cappedSum:0;
                    result.ArrayPowerW[hour]+=delivered;
                    result.InputDcKwh+=source*energyFactor;
                    result.DcWiringLossKwh+=(source-inverterInput)*energyFactor;
                    result.ConversionLossKwh+=(inverterInput-unclipped)*energyFactor;
                    result.ClippingLossKwh+=(unclipped-clipped)*energyFactor;
                    result.AcWiringLossKwh+=(clipped-delivered)*energyFactor;
                }
            }
            var monthly = new SortedDictionary<string, double>();
            var starts = PvSeries.ValidateTime(dc.IntervalStarts, dc.StepHours);
            for (int hour = 0; hour < hours; hour++) {
                var start = starts[hour];
                var end = start.AddHours(dc.StepHours);
                while (start < end) {
                    var monthEnd = new DateTimeOffset(start.Year, start.Month, 1, 0, 0, 0, start.Offset).AddMonths(1);
                    var stop = monthEnd < end ? monthEnd : end;
                    string key = start.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                    if (!monthly.ContainsKey(key)) monthly[key] = 0;
                    monthly[key] += result.ArrayPowerW[hour] * (stop - start).TotalHours / 1000;
                    start = stop;
                }
            }
            result.Months = monthly.Keys.ToArray();
            result.MonthlyEnergyKwh = monthly.Values.ToArray();
            result.TotalAcKwh = result.ArrayPowerW.Sum() * energyFactor;
            result.Validate();
            return result;
        }
    }

    public class PvAcCalculatorComponent : GH_Component {
        public PvAcCalculatorComponent() : base("Pika PV AC Energy", "PV AC",
            "Converts hourly module DC to AC and reports monthly energy and staged losses. Required inputs: DC Results and Electrical Config. Independent module inputs assigned to physical inverters; conversion and total clipping are applied per inverter.",
            "Pika", "03 PV Generation") {}
        public override Guid ComponentGuid => new Guid("2338027d-f872-435e-994c-dff03d75fdd1");
        protected virtual bool ReorderedOutputs=>true;
        protected virtual bool ChartOutputs=>true;
        protected override Bitmap Icon => Assets.Icon("03_Pika_PV_AC_Energy");

        protected override void RegisterInputParams(GH_InputParamManager p) {
            p.AddGenericParameter("DC Results", "DC", "PV Energy Calculator → DC Results. Includes timestamped module DC in W and applied soiling.", GH_ParamAccess.item);
            p.AddGenericParameter("Electrical Config", "Config", "PV Electrical Config output. Explicit panel-to-MPPT-to-inverter assignments and ratings. Panel IDs and module specs must match DC Results; legacy one-panel configs remain supported.", GH_ParamAccess.item);
            int losses = p.AddGenericParameter("Losses", "Losses", "Optional PV Loss Assumptions. Applies DC wiring and AC wiring once. Soiling is already applied upstream in the DC calculator.", GH_ParamAccess.item);
            p[losses].Optional = true;
        }
        protected override void RegisterOutputParams(GH_OutputParamManager p) {
            if(ReorderedOutputs){
            p.AddNumberParameter("Total AC Energy", "AC kWh", "Delivered AC energy over the supplied period, kWh. Includes inverter conversion, clipping and wiring losses.", GH_ParamAccess.item);
            p.AddTextParameter("Monthly AC Energy", "Monthly AC", "Year-month: delivered AC energy in kWh, one item per month (e.g. 2026-01: 123.456 kWh). Partial simulation months contain only the supplied intervals.", GH_ParamAccess.list);
            p.AddTextParameter("Hourly AC Power", "AC Time", "Array AC power labeled MM/dd HH:mm | W in EPW local standard time.", GH_ParamAccess.list);
                p.AddTextParameter("Hourly Panel AC Power", "Panel AC", "Panel ID | ISO local timestamp | W, branch {panel index}. Allocated shares of each physical inverter output after clipping and wiring; not independently measured AC.", GH_ParamAccess.tree);
            p.AddTextParameter("Loss Breakdown", "Losses", "Staged kWh and percent of input DC. Input DC = DC wiring + conversion + clipping + AC wiring + delivered AC. Soiling is accounted upstream.", GH_ParamAccess.list);
            p.AddTextParameter("Report", "Report", "Inverter assignment, staged-loss assumptions, units and period.", GH_ParamAccess.item);
                p.AddGenericParameter("Chart Data", "Chart", "Common DC/AC time series with panel IDs, hourly W, interval duration, monthly integration and solar metadata. Retained for downstream numeric workflows; use Viewer Data for Pika Results Viewer.", GH_ParamAccess.item);
            }else{
            p.AddNumberParameter("Total AC Energy", "AC kWh", "Delivered AC energy over the supplied period, kWh. Includes inverter conversion, clipping and wiring losses.", GH_ParamAccess.item);
            p.AddTextParameter("Hourly AC Power", "AC Time", "Array AC power labeled MM/dd HH:mm | W in EPW local standard time.", GH_ParamAccess.list);
            p.AddTextParameter("Monthly AC Energy", "Monthly AC", "Year-month: delivered AC energy in kWh, one item per month (e.g. 2026-01: 123.456 kWh). Partial simulation months contain only the supplied intervals.", GH_ParamAccess.list);
            p.AddTextParameter("Loss Breakdown", "Losses", "Staged kWh and percent of input DC. Input DC = DC wiring + conversion + clipping + AC wiring + delivered AC. Soiling is accounted upstream.", GH_ParamAccess.list);
            p.AddTextParameter("Report", "Report", "Inverter assignment, staged-loss assumptions, units and period.", GH_ParamAccess.item);
            if(ChartOutputs) {
                p.AddTextParameter("Hourly Panel AC Power", "Panel AC", "Panel ID | ISO local timestamp | W, branch {panel index}. Allocated shares of each physical inverter output after clipping and wiring; not independently measured AC.", GH_ParamAccess.tree);
                p.AddGenericParameter("Chart Data", "Chart", "Common DC/AC time series with panel IDs, hourly W, interval duration, monthly integration and solar metadata. Retained for downstream numeric workflows; use Viewer Data for Pika Results Viewer.", GH_ParamAccess.item);
            }
            }
            p.AddGenericParameter("AC Power Data", "AC Power Data", "Structured delivered AC interval power in W, timestamps and weather source. Connect to Pika Energy Balance AC Power Data. Existing losses are already applied.", GH_ParamAccess.item);
            if(ChartOutputs && ReorderedOutputs) p.AddGenericParameter("Viewer Data","Viewer Data","AC series and loss ledger → Pika Results Viewer.",GH_ParamAccess.item);
        }
        protected override void SolveInstance(IGH_DataAccess da) { PikaPortNames.Refresh(this);
            Message = null;
            foreach (var output in Params.Output) output.ClearData();
            try {
                IGH_Goo dcInput = null, configInput = null, lossInput = null;
                if (!da.GetData(0, ref dcInput) || !da.GetData(1, ref configInput)) return;
                var dc = PvPanelCatalog.Unwrap<PvDcData>(dcInput).Data;
                var config = PvPanelCatalog.Unwrap<PvElectricalData>(configInput).Data;
                var losses = new PvLossSettings();
                bool hasLosses = da.GetData(2, ref lossInput);
                if (hasLosses) losses = PvPanelCatalog.Unwrap<PvLossData>(lossInput).Data;
                else if (Params.Input[2].SourceCount > 0)
                    throw new ArgumentException("Connected Losses contains no valid data. Resolve its upstream errors.");
                if (hasLosses && Math.Abs(losses.SoilingPct - dc.SoilingPct) > 1e-9)
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                        $"Soiling is {dc.SoilingPct}% in DC Results. Connect this Losses object to the DC calculator to apply its {losses.SoilingPct}% soiling setting.");
                var result = PvAcEngine.Calculate(dc, config, losses);
                var dates = PvSeries.ValidateTime(result.IntervalStarts, result.StepHours);
                da.SetData(0, result.TotalAcKwh);
                da.SetDataList(ReorderedOutputs?2:1, result.ArrayPowerW.Select((v, i) =>
                    dates[i].ToString("MM/dd HH:mm", CultureInfo.InvariantCulture) + " | " +
                    v.ToString("0.###", CultureInfo.InvariantCulture) + " W"));
                string Row(string label, double energy) => label + " | " +
                    energy.ToString("0.######", CultureInfo.InvariantCulture) + " kWh | " +
                    (result.InputDcKwh > 0 ? energy / result.InputDcKwh * 100 : 0).ToString("0.###", CultureInfo.InvariantCulture) + "% of input DC";
                da.SetDataList(ReorderedOutputs?1:2, result.Months.Select((month, i) => month + ": " + result.MonthlyEnergyKwh[i].ToString("0.###", CultureInfo.InvariantCulture) + " kWh"));
                da.SetDataList(ReorderedOutputs?4:3, new[] {
                    Row("Input DC after upstream soiling", result.InputDcKwh),
                    Row("DC wiring loss", result.DcWiringLossKwh),
                    Row("Inverter conversion loss", result.ConversionLossKwh),
                    Row("Inverter clipping loss", result.ClippingLossKwh),
                    Row("AC wiring loss", result.AcWiringLossKwh),
                    Row("Delivered AC", result.TotalAcKwh)
                });
                var resolved=PvInverterValidation.Resolve(config,dc);
                var fullReport=$"{resolved.Select(c=>c.InverterId).Distinct().Count()} physical inverters, each {config.Inverter.AcPowerW} W AC; {config.Inverter.MpptCount} MPPT per inverter. Generic PVWatts curve at {config.Inverter.EfficiencyPct}% model efficiency. DC wiring {losses.DcWiringPct}%, AC wiring {losses.AcWiringPct}%; upstream soiling {dc.SoilingPct}% retained once. "+
                    (!hasLosses?"Losses input omitted: DC and AC wiring assumed 0%. ":"")+"Period "+dc.IntervalStarts.First()+" to "+dc.IntervalStarts.Last()+". Loss order: DC wiring → conversion → clipping → AC wiring. Panel AC contributions are proportional allocations of each inverter's modeled output, not independent panel measurements. "+PvInverterValidation.Notes(config.Inverter)+" "+config.ValidationNote+" "+dc.SelectionNote;da.SetData(ReorderedOutputs?5:4,fullReport);
                if(ChartOutputs) {
                    da.SetDataTree(ReorderedOutputs?3:5,PvGenerationSeries.HourlyText(result.PanelIds,result.IntervalStarts,result.PanelPowerW));
                    da.SetData(6,new PvGenerationData(PvGenerationSeries.FromAc(result)));
                }
                da.SetData(ChartOutputs ? 7 : 5, new PvAcData(result));
                if(ChartOutputs && ReorderedOutputs){var viewerResult=PikaResults.Ac(result);viewerResult.Notes=viewerResult.Notes.Concat(new[]{fullReport}).ToArray();da.SetData(8,new PikaResultsData(viewerResult));}
                Message = $"{result.TotalAcKwh:0.##} kWh AC";
            } catch (Exception error) {
                foreach (var output in Params.Output) output.ClearData();
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, error.Message);
            }
        }
    }
}
