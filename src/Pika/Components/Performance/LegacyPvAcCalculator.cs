using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;

namespace PlugInSolar {
    public sealed class LegacyPvAcCalculatorComponent : GH_Component {
        public LegacyPvAcCalculatorComponent() : base("PV AC Calculator", "PV AC",
            "Converts hourly module DC to AC and reports monthly energy and staged losses. Required inputs: DC Results and Electrical Config. Independent module inputs assigned to physical inverters; conversion and total clipping are applied per inverter.",
            "Pika", "02 Performance") {}
        public override Guid ComponentGuid => new Guid("991921af-a7fb-4456-a784-660308cb439a");
        public override GH_Exposure Exposure => GH_Exposure.hidden;
        protected override Bitmap Icon => Assets.Icon("03_Pika_PV_DC_Energy");

        protected override void RegisterInputParams(GH_InputParamManager p) {
            p.AddGenericParameter("DC Results", "DC", "PV Energy Calculator → DC Results. Includes timestamped module DC in W and applied soiling.", GH_ParamAccess.item);
            p.AddGenericParameter("Electrical Config", "Config", "PV Electrical Config output. Explicit panel-to-MPPT-to-inverter assignments and ratings. Panel IDs and module specs must match DC Results; legacy one-panel configs remain supported.", GH_ParamAccess.item);
            int losses = p.AddGenericParameter("Losses", "Losses", "Optional PV Loss Assumptions. Applies DC wiring and AC wiring once. Soiling is already applied upstream in the DC calculator.", GH_ParamAccess.item);
            p[losses].Optional = true;
        }
        protected override void RegisterOutputParams(GH_OutputParamManager p) {
            p.AddNumberParameter("Total AC Energy", "AC kWh", "Delivered AC energy over the supplied period, kWh. Includes inverter conversion, clipping and wiring losses.", GH_ParamAccess.item);
            p.AddTextParameter("Hourly AC Power", "AC Time", "Array AC power labeled MM/dd HH:mm | W in EPW local standard time.", GH_ParamAccess.list);
            p.AddTextParameter("Months", "Months", "Local year-month labels matching Monthly AC Energy. Partial periods yield partial months.", GH_ParamAccess.list);
            p.AddNumberParameter("Monthly AC Energy", "Monthly kWh", "AC kWh for each Months entry.", GH_ParamAccess.list);
            p.AddTextParameter("Loss Breakdown", "Losses", "Staged kWh and percent of input DC. Input DC = DC wiring + conversion + clipping + AC wiring + delivered AC. Soiling is accounted upstream.", GH_ParamAccess.list);
            p.AddGenericParameter("AC Results", "Results", "Structured hourly panel/array AC, timestamps, monthly energy and the loss ledger. Suitable for downstream storage analysis.", GH_ParamAccess.item);
            p.AddNumberParameter("Hourly AC Values", "AC W", "Numeric array AC power in W, aligned with Hourly AC Power.", GH_ParamAccess.list);
            p.AddTextParameter("Report", "Report", "Inverter assignment, staged-loss assumptions, units and period.", GH_ParamAccess.item);
        }
        protected override void SolveInstance(IGH_DataAccess da) {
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
                da.SetDataList(1, result.ArrayPowerW.Select((v, i) =>
                    dates[i].ToString("MM/dd HH:mm", CultureInfo.InvariantCulture) + " | " +
                    v.ToString("0.###", CultureInfo.InvariantCulture) + " W"));
                da.SetDataList(2, result.Months);
                da.SetDataList(3, result.MonthlyEnergyKwh);
                string Row(string label, double energy) => label + " | " +
                    energy.ToString("0.######", CultureInfo.InvariantCulture) + " kWh | " +
                    (result.InputDcKwh > 0 ? energy / result.InputDcKwh * 100 : 0).ToString("0.###", CultureInfo.InvariantCulture) + "% of input DC";
                da.SetDataList(4, new[] {
                    Row("Input DC after upstream soiling", result.InputDcKwh),
                    Row("DC wiring loss", result.DcWiringLossKwh),
                    Row("Inverter conversion loss", result.ConversionLossKwh),
                    Row("Inverter clipping loss", result.ClippingLossKwh),
                    Row("AC wiring loss", result.AcWiringLossKwh),
                    Row("Delivered AC", result.TotalAcKwh)
                });
                da.SetData(5, new PvAcData(result));
                da.SetDataList(6, result.ArrayPowerW);
                var resolved=PvInverterValidation.Resolve(config,dc);
                da.SetData(7,$"{resolved.Select(c=>c.InverterId).Distinct().Count()} physical inverters, each {config.Inverter.AcPowerW} W AC; {config.Inverter.MpptCount} MPPT per inverter. Generic PVWatts curve at {config.Inverter.EfficiencyPct}% model efficiency. DC wiring {losses.DcWiringPct}%, AC wiring {losses.AcWiringPct}%; upstream soiling {dc.SoilingPct}% retained once. "+
                    (!hasLosses?"Losses input omitted: DC and AC wiring assumed 0%. ":"")+"Period "+dc.IntervalStarts.First()+" to "+dc.IntervalStarts.Last()+". Loss order: DC wiring → conversion → clipping → AC wiring. Panel AC contributions are proportional allocations of each inverter's modeled output, not independent panel measurements. "+PvInverterValidation.Notes(config.Inverter)+" "+config.ValidationNote+" "+dc.SelectionNote);
                Message = $"{result.TotalAcKwh:0.##} kWh AC";
            } catch (Exception error) {
                foreach (var output in Params.Output) output.ClearData();
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, error.Message);
            }
        }
    }
}
