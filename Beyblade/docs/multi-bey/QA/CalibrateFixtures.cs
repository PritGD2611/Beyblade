var root = System.IO.Path.GetFullPath("docs/multi-bey/QA/Native-Integrated2");
System.IO.Directory.CreateDirectory(root);
System.IO.File.WriteAllText(System.IO.Path.Combine(root,"rift-old-loss.json"), BeybladeCombat.CareerFixtureCalibration.Measure("rift_pursuit",0,false,"blade_zephyr","ratchet_standard","tip_needle",BeybladeCombat.SpinDirection.Left,0f,8f,.25f,UnityEngine.Vector2.zero));
System.IO.File.WriteAllText(System.IO.Path.Combine(root,"rift-old-miss.json"), BeybladeCombat.CareerFixtureCalibration.Measure("rift_pursuit",0,false,"blade_ember","ratchet_standard","tip_flat",BeybladeCombat.SpinDirection.Right,0f,8f,.25f,UnityEngine.Vector2.zero));
System.IO.File.WriteAllText(System.IO.Path.Combine(root,"endurance-standard.json"), BeybladeCombat.CareerFixtureCalibration.RunCup("endurance_cup",0,false,"ratchet_standard",.95f,false,false,16,"win",false));
System.IO.File.WriteAllText(System.IO.Path.Combine(root,"endurance-anchor.json"), BeybladeCombat.CareerFixtureCalibration.RunCup("endurance_cup",0,false,"ratchet_anchor",.95f,true,false,32,"win",false));
System.IO.File.WriteAllText(System.IO.Path.Combine(root,"vortex-anchor.json"), BeybladeCombat.CareerFixtureCalibration.RunEncounter("vortex_reserve","ratchet_anchor",.95f,true,false,"clear",32));
return "Measured fixture results saved in " + root;
