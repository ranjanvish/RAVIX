import unittest,tempfile,json,sys
from pathlib import Path
from unittest.mock import patch
if not (Path(__file__).parent/'hyperframes_engine.py').exists():sys.path.insert(0,str(Path(__file__).resolve().parent.parent))
import hyperframes_engine as h
class BridgeTests(unittest.TestCase):
 def setUp(self):
  self.temp=tempfile.TemporaryDirectory();self.root=Path(self.temp.name);h.ROOT=self.root/'data';h.ROOT.mkdir();self.project=self.root/'project';self.project.mkdir();(self.project/'index.html').write_text('<html></html>');self.p=h.mutate({'action':'register','data':{'path':str(self.project)}})
 def tearDown(self):self.temp.cleanup()
 def test_register_preserves_project(self):
  self.assertEqual(h.mutate({'action':'register','data':{'path':str(self.project)}})['id'],self.p['id'])
 def test_read_edit_conflict_and_escape(self):
  q={'action':'read_file','project_id':self.p['id'],'data':{'path':'index.html'}};r=h.handle(q)
  edit={'action':'write_file','project_id':self.p['id'],'data':{'path':'index.html','content':'new','expected_sha256':r['sha256']}}
  h.mutate(edit)
  with self.assertRaisesRegex(ValueError,'File changed'):h.mutate(edit)
  with self.assertRaises(ValueError):h.safe(self.p,'../outside.html')
  self.assertEqual((self.project/'index.html').read_text(),'new')
 def test_dedup_and_payload_conflict(self):
  q={'action':'preview','project_id':self.p['id'],'request_id':'test-request-001'}
  with patch.object(h.subprocess,'Popen') as launch:
   first=h.handle(dict(q));second=h.handle(dict(q));self.assertEqual(first['job_id'],second['job_id']);self.assertEqual(launch.call_count,1)
   with self.assertRaisesRegex(ValueError,'different payload'):h.handle(dict(q,action='render'))
 def test_failed_launch_receipt(self):
  q={'action':'preview','project_id':self.p['id'],'request_id':'failed-request-001'}
  with patch.object(h.subprocess,'Popen',side_effect=OSError('launch failed')):
   with self.assertRaises(OSError):h.handle(dict(q))
  retry=h.handle(dict(q));self.assertEqual(h.handle({'action':'job','job_id':retry['job_id']})['status'],'failed')
 def test_render_check_blocks_bad_video(self):
  with patch.object(h,'execute',return_value='{"ok":false}') as call:
   with self.assertRaisesRegex(ValueError,'Fix video'):h.mutate({'action':'render','project_id':self.p['id'],'_job_id':'a'*32})
   self.assertEqual(call.call_count,1)
 def test_check_report_with_cli_logs(self):
  self.assertTrue(h.report_json('[GPU] ready\n{"ok":true,"lint":{"ok":true}}\n')['ok'])
 def test_no_shell_or_overwrite_assets(self):
  with self.assertRaises(ValueError):h.handle({'action':'command','request_id':'bad-command'})
  img=self.root/'img.png';img.write_bytes(b'media');q={'action':'import_asset','project_id':self.p['id'],'data':{'source':str(img),'name':'image.png'}}
  h.mutate(q)
  with self.assertRaises(ValueError):h.mutate(q)
if __name__=='__main__':unittest.main()
